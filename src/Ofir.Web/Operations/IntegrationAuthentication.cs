using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Ofir.Infrastructure;

namespace Ofir.Web.Operations;

public sealed class IntegrationAuthentication:IDisposable
{
    public bool Enabled{get;}
    public string Issuer{get;}
    public string Audience{get;}
    public string? Authority{get;}
    public bool IsLocalSimulator=>publicKey is not null;
    private readonly RSA? publicKey;
    public IntegrationAuthentication(IConfiguration config,IHostEnvironment environment)
    {
        Enabled=config.GetValue<bool>("Integration:Enabled");Issuer=config["Integration:Issuer"]??"";Audience=config["Integration:Audience"]??"";Authority=config["Integration:Authority"];
        if(!Enabled)return;
        if(!Uri.TryCreate(Issuer,UriKind.Absolute,out var issuer)||issuer.Scheme!="https"||Issuer.Length>300||Audience.Length is <1 or >200)
            throw new InvalidOperationException("OFIR_INTEGRATION_CONFIG_INVALID: configure emissor HTTPS e audiência.");
        if(config["Integration:DevelopmentPublicKeyPem"] is {Length:>0} pem)
        {
            if(!environment.IsDevelopment())throw new InvalidOperationException("OFIR_INTEGRATION_CONFIG_INVALID: chave de simulador só é permitida em Development.");
            try{publicKey=RSA.Create();publicKey.ImportFromPem(pem);if(publicKey.KeySize<2048)throw new CryptographicException();}
            catch(Exception error)when(error is CryptographicException or ArgumentException){publicKey?.Dispose();throw new InvalidOperationException("OFIR_INTEGRATION_CONFIG_INVALID: chave pública do simulador inválida.");}
        }
        else if(!Uri.TryCreate(Authority,UriKind.Absolute,out var authority)||authority.Scheme!="https")
            throw new InvalidOperationException("OFIR_INTEGRATION_CONFIG_INVALID: configure a autoridade OIDC HTTPS.");
    }
    public void Configure(JwtBearerOptions options)
    {
        options.MapInboundClaims=false;options.SaveToken=false;options.IncludeErrorDetails=false;options.RequireHttpsMetadata=true;
        if(Enabled&&!IsLocalSimulator)options.Authority=Authority;
        options.TokenValidationParameters=new TokenValidationParameters
        {
            ValidateIssuer=true,ValidIssuer=Issuer,ValidateAudience=true,ValidAudience=Audience,
            ValidateIssuerSigningKey=true,RequireSignedTokens=true,ValidateLifetime=true,RequireExpirationTime=true,
            ClockSkew=TimeSpan.FromSeconds(15),ValidAlgorithms=[SecurityAlgorithms.RsaSha256],
            IssuerSigningKey=publicKey is null?null:new RsaSecurityKey(publicKey)
        };
        options.Events=new JwtBearerEvents
        {
            OnMessageReceived=context=>
            {
                if(!Enabled || IsLocalSimulator && (context.HttpContext.Connection.RemoteIpAddress is not {} ip||!IPAddress.IsLoopback(ip)))context.NoResult();
                return Task.CompletedTask;
            },
            OnTokenValidated=async context=>
            {
                var subject=context.Principal?.FindFirst("sub")?.Value;
                if(subject is null||!Guid.TryParse(context.HttpContext.Request.RouteValues["empresaId"]?.ToString(),out var company)||
                    !Guid.TryParse(context.HttpContext.Request.RouteValues["estabelecimentoId"]?.ToString(),out var branch)){context.Fail("Identidade inválida.");return;}
                var service=context.HttpContext.RequestServices.GetRequiredService<IntegrationIdentityService>();
                var actor=await service.ResolveAsync(context.SecurityToken.Issuer,subject,company,branch,context.HttpContext.RequestAborted);
                if(actor is null)context.Fail("Identidade indisponível.");else context.Principal=actor;
            },
            OnChallenge=async context=>{context.HandleResponse();await HttpProblems.WriteAsync(context.HttpContext,401);},
            OnForbidden=context=>HttpProblems.WriteAsync(context.HttpContext,403)
        };
    }
    public void Dispose()=>publicKey?.Dispose();
}
