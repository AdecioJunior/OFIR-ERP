using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed record PlanningSetupRow(int Sequencia,string Fase,Guid PostoId,string Posto,bool Ativo,string Calendario,bool TempoConfigurado)
{
    public bool CalendarioConfigurado=>Calendario=="Configurado";
    public bool Pendente=>!Ativo || !CalendarioConfigurado || !TempoConfigurado;
}

public sealed partial class PcpService
{
    public async Task<IReadOnlyList<PlanningSetupRow>> PlanningSetupAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid plan,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.gerir",ct);
        await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<PlanningSetupRow>(new CommandDefinition("""
            SELECT e.sequencia,f.codigo||' — '||f.nome AS Fase,p.id AS PostoId,p.codigo||' — '||p.nome AS Posto,
                (p.ativo AND f.ativo) AS Ativo,
                CASE WHEN cal.id IS NULL THEN 'Não configurado' WHEN NOT cal.ativo THEN 'Inativo' ELSE 'Configurado' END AS Calendario,
                EXISTS(SELECT 1 FROM prod.tempos t WHERE t.empresa_id=e.empresa_id AND t.roteiro_id=e.roteiro_id AND t.sequencia=e.sequencia) AS TempoConfigurado
            FROM prod.roteiros r
            JOIN prod.roteiro_etapas e ON e.empresa_id=r.empresa_id AND e.roteiro_id=r.id
            JOIN prod.fases f ON f.empresa_id=e.empresa_id AND f.id=e.fase_id
            JOIN prod.postos p ON p.empresa_id=e.empresa_id AND p.estabelecimento_id=r.estabelecimento_id AND p.id=e.posto_id
            LEFT JOIN LATERAL(SELECT id,ativo FROM prod.calendarios c WHERE c.empresa_id=p.empresa_id AND c.posto_id=p.id ORDER BY revisao DESC LIMIT 1) cal ON true
            WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch AND r.id=@Plan AND r.situacao='L' AND r.modelo_consumo=3
            ORDER BY e.sequencia
            """,new{Company=company,Branch=branch,Plan=plan},cancellationToken:ct))).AsList();
    }
}
