using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Web.Operations;
namespace Ofir.Web.Pages;

[Authorize]
public sealed class IntegracaoAcessosModel(IntegrationIdentityService identities,AccessService access,IntegrationAuthentication configuration):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public bool Novo{get;set;}
    [BindProperty]public Entry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public IReadOnlyList<IntegrationProfile> Rows{get;private set;}=[];
    public string Issuer=>configuration.Issuer;
    public bool Enabled=>configuration.Enabled;
    public bool Simulator=>configuration.IsLocalSimulator;
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest();
        try{Rows=await identities.ListAsync(User,EmpresaId,EstabelecimentoId,Pagina,ct);return Page();}catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        Novo=true;
        try
        {
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"integracoes.gerir",ct);
            if(!Enabled)ModelState.AddModelError("","Configure o emissor de autenticação antes de autorizar um acesso.");
            if(ModelState.IsValid)
            {
                var permissions=new List<string>();if(Input.Read)permissions.Add("producao.consultar");if(Input.Report)permissions.Add("producao.apontar");
                await identities.CreateAsync(User,EmpresaId,EstabelecimentoId,Input.Description??"",Issuer,Input.Subject??"",permissions.ToArray(),DateTime.SpecifyKind(Input.ExpiresUtc!.Value,DateTimeKind.Utc),ct);
                Message="Acesso autorizado. A autenticação permanece a cargo do emissor configurado; nenhum token foi gerado nesta tela.";
                return RedirectToPage(new{EmpresaId,EstabelecimentoId});
            }
        }
        catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}catch(PostgresException e)when(e.SqlState==PostgresErrorCodes.UniqueViolation){ModelState.AddModelError("","Este identificador já foi cadastrado para o emissor e a unidade. Use um novo identificador para substituir um acesso revogado.");}
        return Page();
    }
    public async Task<IActionResult> OnPostRevokeAsync(Guid id,long versao,CancellationToken ct)
    {
        foreach(var key in ModelState.Keys.Where(k=>k.StartsWith("Input.",StringComparison.Ordinal)).ToArray())ModelState.Remove(key);
        if(!ModelState.IsValid)return BadRequest();
        try{await identities.RevokeAsync(User,EmpresaId,EstabelecimentoId,id,versao,ct);Message="Acesso revogado. Novas operações deste acesso serão recusadas.";}
        catch(AccessDeniedException){return Forbid();}catch(CatalogConflictException){Message="O acesso mudou. Confira a situação atual.";}
        return RedirectToPage(new{EmpresaId,EstabelecimentoId});
    }
    public sealed class Entry
    {
        [Required,StringLength(120)]public string? Description{get;set;}
        [Required,StringLength(200)]public string? Subject{get;set;}
        [Required]public DateTime? ExpiresUtc{get;set;}
        public bool Read{get;set;}
        public bool Report{get;set;}
    }
}
