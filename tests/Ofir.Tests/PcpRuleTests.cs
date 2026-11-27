using Ofir.Infrastructure;
using Ofir.Producao;
namespace Ofir.Tests;
public sealed class PcpRuleTests
{
    [Fact]public void DecimalDurationsAreConservativeAndLotCyclesDoNotInflateQuantity()
    {
        Assert.Equal(330,PcpRules.Duration(300,new(30,1,"U")).Minutos);
        var lot=PcpRules.Duration(250,new(0,10,"L",100));Assert.Equal(3,lot.Ciclos);Assert.Equal(30,lot.Minutos);
        Assert.Equal(2,PcpRules.Duration(1,new(0.1m,1.1m,"F")).Minutos);
        Assert.Throws<CatalogValidationException>(()=>PcpRules.Duration(250,new(0,1,"L",0)));
        Assert.Throws<CatalogValidationException>(()=>PcpRules.Duration(250,new(-1,1,"U")));
        Assert.Throws<CatalogValidationException>(()=>PcpRules.Duration(decimal.MaxValue,new(1,1,"U")));
    }
    [Fact]public void CalendarUnionsIntervalsSubtractsStopsAndSplitsMidnight()
    {
        var monday=new DateOnly(2026,11,23);
        var calendar=new CalendarInput("America/Sao_Paulo",true,[new(1,[new(480,720),new(780,1020),new(480,600)])],[]);
        Assert.Equal(480,PcpRules.Capacity(calendar,monday));
        var stop=calendar with{Excecoes=[new(monday,[new(480,720),new(780,1020)],[new(540,600)])]};Assert.Equal(420,PcpRules.Capacity(stop,monday));
        var night=calendar with{Semana=[new(1,[new(1320,1560)])]};Assert.Equal(120,PcpRules.Capacity(night,monday));Assert.Equal(120,PcpRules.Capacity(night,monday.AddDays(1)));
        Assert.Equal(0,PcpRules.Capacity(night with{Excecoes=[new(monday.AddDays(1),[],[])]},monday.AddDays(1)));
        Assert.Throws<CatalogValidationException>(()=>PcpRules.Capacity(calendar with{Fuso="unknown/test"},monday));
    }
}
