using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class UsuariosModel(UserAdministrationService users, AccessService access,BranchAccessService branchAccess) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId { get; set; }
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId { get; set; }
    [BindProperty(SupportsGet=true)] public bool Novo {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? EditId {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? UnidadeAlvoId {get;set;}
    public IReadOnlyList<BranchRow> ManagedBranches {get;private set;}=[];
    public AccessScope? MatrixAuthority {get;private set;}
    public bool CanEditSelf=>UnidadeAlvoId.HasValue && UnidadeAlvoId!=EstabelecimentoId;
    public string TargetName=>ManagedBranches.SingleOrDefault(b=>b.Id==UnidadeAlvoId)?.Nome??Scope?.Estabelecimento??"";
    public IReadOnlyList<ManagedUser> Users { get; private set; } = [];
    public string[] Delegable { get; private set; } = [];
    public AccessScope? Scope { get; private set; }
    [TempData] public string? Message { get; set; }
    public Guid ActorId => AccessService.ActorId(User);
    public ManagedUser? EditingUser=>Users.SingleOrDefault(u=>u.Id==EditId);
    public static string PermissionName(string permission) => permission switch {
        "cadastros.consultar" => "Consultar cadastros",
        "cadastros.gerir" => "Manter cadastros",
        "organizacao.gerir" => "Configurar empresa, matriz e filiais",
        "acessos.gerir" => "Administrar usuários e permissões",
        "estoque.consultar" => "Consultar saldos e extrato de estoque",
        "estoque.movimentar" => "Registrar entradas e saídas de estoque",
        "estoque.reservar" => "Criar, liberar e consumir minhas reservas",
        "estoque.estornar" => "Estornar movimentações de estoque",
        "estoque.expedir" => "Expedir transferências",
        "estoque.receber" => "Receber transferências e retornos",
        "estoque.destinar" => "Decidir destinação de avarias, recusas e retornos",
        "estoque.qualidade" => "Alterar a qualidade dos lotes da empresa",
        "producao.consultar" => "Consultar produção, roteiros e ordens",
        "producao.gerir" => "Manter fases, postos, roteiros e liberar ordens",
        "producao.apontar" => "Iniciar e apontar minhas fases de produção",
        "producao.estornar" => "Estornar apontamentos de produção",
        "compras.consultar" => "Consultar pedidos de compra e recebimentos vinculados",
        "compras.gerir" => "Criar, editar e cancelar saldo de pedidos de compra",
        "compras.aprovar" => "Aprovar e reprovar pedidos de compra",
        "compras.receber" => "Receber materiais de pedidos de compra",
        "compras.requisicoes.consultar" => "Consultar requisições de compra e seu histórico",
        "compras.requisicoes.gerir" => "Criar, editar e cancelar requisições de compra",
        _ => "Permissão indisponível"
    };
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || (Novo && EditId.HasValue))return BadRequest();
        try {
            var scopes=await access.ListScopesAsync(User,ct);
            Scope=scopes.SingleOrDefault(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
            if(Scope is null) return Forbid();
            MatrixAuthority=scopes.SingleOrDefault(s=>s.EmpresaId==EmpresaId && s.Tipo=="M" && s.CanManageOrganization && s.CanManageAccess);
            if(MatrixAuthority?.EstabelecimentoId==EstabelecimentoId)ManagedBranches=await branchAccess.BranchesAsync(User,EmpresaId,EstabelecimentoId,ct);
            if(UnidadeAlvoId.HasValue){
                if(Novo)return BadRequest();
                Users=await branchAccess.ListAsync(User,EmpresaId,EstabelecimentoId,UnidadeAlvoId.Value,ct);
                Delegable=await branchAccess.DelegableAsync(User,EmpresaId,EstabelecimentoId,UnidadeAlvoId.Value,ct);
            }else{
                Users=await users.ListAsync(User,EmpresaId,EstabelecimentoId,ct);
                Delegable=(await users.DelegableAsync(User,EmpresaId,EstabelecimentoId,ct)).Where(UserAdministrationService.Permissions.Contains).ToArray();
            }
            if(EditId.HasValue && EditingUser is null)return NotFound();
            return Page();
        } catch (AccessDeniedException) { return Forbid(); }
    }
    public Task<IActionResult> OnPostCreateAsync(string login,string name,string password,string[] permissions,CancellationToken ct) =>
        UnidadeAlvoId.HasValue?Task.FromResult<IActionResult>(Forbid()):Save(()=>users.CreateAsync(User,EmpresaId,EstabelecimentoId,login??"",name??"",password??"",permissions,ct));
    public Task<IActionResult> OnPostPermissionsAsync(Guid id,long version,string[] permissions,CancellationToken ct) =>
        Save(()=>UnidadeAlvoId is {} target?branchAccess.SaveAsync(User,EmpresaId,EstabelecimentoId,target,id,version,permissions,ct):users.SavePermissionsAsync(User,EmpresaId,EstabelecimentoId,id,version,permissions,ct));
    private async Task<IActionResult> Save(Func<Task<Guid>> operation)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await operation(); Message="Acesso salvo para a unidade selecionada."; }
        catch (AccessDeniedException) { return Forbid(); }
        catch (CatalogValidationException e) { Message=e.Message; }
        catch (CatalogConflictException) { Message="Acesso alterado por outra operação ou fora das suas permissões. Atualize a tela."; }
        catch (PostgresException e) when (e.SqlState==PostgresErrorCodes.UniqueViolation) { Message="Não foi possível criar esta conta. Utilize outro login ou solicite apoio ao responsável."; }
        // Post/Redirect/Get não guarda senhas no TempData ou no HTML.
        return RedirectToPage(new { EmpresaId,EstabelecimentoId,UnidadeAlvoId });
    }
}
