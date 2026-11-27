using Ofir.Infrastructure;
namespace Ofir.Producao;

// Minutos locais nominais: intervalos [início,fim), com fim até 2880 para cruzar meia-noite.
public sealed record WorkInterval(int Inicio,int Fim);
public sealed record WeekWork(int Dia,WorkInterval[] Intervalos);
public sealed record DayWork(DateOnly Data,WorkInterval[] Jornada,WorkInterval[] Paradas);
public sealed record CalendarInput(string Fuso,bool Ativo,WeekWork[] Semana,DayWork[] Excecoes);
public sealed record TimeInput(decimal Preparacao,decimal Execucao,string Modalidade,decimal BaseLote=1);
public sealed record DurationCalculation(decimal Ciclos,decimal Bruto,decimal Minutos,string Memoria);
public static class PcpRules
{
    public static DurationCalculation Duration(decimal quantity,TimeInput time)
    {
        ProductionRules.Quantity(quantity);ValidateTime(time);
        try {
            var cycles=time.Modalidade switch {"F"=>1m,"U"=>quantity,_=>decimal.Ceiling(quantity/time.BaseLote)};
            var raw=checked(time.Preparacao+checked(cycles*time.Execucao));
            if(raw>1000000000)throw new CatalogValidationException("Ocupação excede um bilhão de minutos.");
            return new(cycles,raw,decimal.Ceiling(raw),$"{time.Preparacao} min + {cycles} × {time.Execucao} min = {raw} min; teto = {decimal.Ceiling(raw)} min ({time.Modalidade}; quantidade {quantity}; base {time.BaseLote}).");
        }catch(OverflowException){throw new CatalogValidationException("Duração fora do limite.");}
    }
    public static void ValidateTime(TimeInput t)
    {
        if(t.Preparacao<0 || t.Preparacao>1000000000 || decimal.Round(t.Preparacao,6)!=t.Preparacao || t.Execucao<=0 || t.Execucao>1000000000 || decimal.Round(t.Execucao,6)!=t.Execucao || t.Modalidade is not ("F" or "U" or "L"))throw new CatalogValidationException("Informe preparação não negativa e execução positiva em minutos, até seis decimais; modalidade fixa, por unidade ou lote.");
        ProductionRules.Quantity(t.BaseLote);
    }
    public static void ValidateCalendar(CalendarInput c)
    {
        try{TimeZoneInfo.FindSystemTimeZoneById(c.Fuso);}catch(Exception e)when(e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException){throw new CatalogValidationException("Selecione um fuso horário válido.");}
        if(c.Semana.Length>7 || c.Semana.Select(x=>x.Dia).Distinct().Count()!=c.Semana.Length || c.Semana.Any(x=>x.Dia is <0 or >6) || c.Excecoes.Length>1000 || c.Excecoes.Select(x=>x.Data).Distinct().Count()!=c.Excecoes.Length)throw new CatalogValidationException("Dias de calendário inválidos ou duplicados.");
        foreach(var ranges in c.Semana.Select(x=>x.Intervalos).Concat(c.Excecoes.SelectMany(x=>new[]{x.Jornada,x.Paradas})))
            if(ranges.Length>48 || ranges.Any(x=>x.Inicio<0 || x.Inicio>=1440 || x.Fim<=x.Inicio || x.Fim>2880))throw new CatalogValidationException("Intervalos inválidos: início de 0 a 1439 e fim posterior até 2880 minutos; máximo 48 por dia.");
    }
    public static int Capacity(CalendarInput calendar,DateOnly date)
    {
        ValidateCalendar(calendar);if(!calendar.Ativo)return 0;
        // Uma exceção datada substitui toda a jornada daquela data, inclusive transbordo anterior.
        WorkInterval[] Work(DateOnly d)=>calendar.Excecoes.SingleOrDefault(x=>x.Data==d)?.Jornada??calendar.Semana.SingleOrDefault(x=>x.Dia==(int)d.DayOfWeek)?.Intervalos??[];
        WorkInterval[] Stops(DateOnly d)=>calendar.Excecoes.SingleOrDefault(x=>x.Data==d)?.Paradas??[];
        var specific=calendar.Excecoes.SingleOrDefault(x=>x.Data==date);
        var work=Work(date).ToList();if(specific is null)work.AddRange(Work(date.AddDays(-1)).Where(x=>x.Fim>1440).Select(x=>new WorkInterval(0,x.Fim-1440)));
        var stops=Stops(date).Concat(Stops(date.AddDays(-1)).Where(x=>x.Fim>1440).Select(x=>new WorkInterval(0,x.Fim-1440))).ToArray();
        var occupied=new bool[1440];foreach(var r in work)for(var m=r.Inicio;m<Math.Min(r.Fim,1440);m++)occupied[m]=true;
        foreach(var r in stops)for(var m=r.Inicio;m<Math.Min(r.Fim,1440);m++)occupied[m]=false;
        return occupied.Count(x=>x);
    }
}
