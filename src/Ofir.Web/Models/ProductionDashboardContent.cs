using Ofir.Infrastructure;
using Ofir.Producao;

namespace Ofir.Web.Models;
public sealed record ProductionDashboardContent(IReadOnlyList<ProductionDashboardRow> Rows,AccessScope Scope,Guid ActorId);
