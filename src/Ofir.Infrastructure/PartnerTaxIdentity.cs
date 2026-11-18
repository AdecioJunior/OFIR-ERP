namespace Ofir.Infrastructure;

public static class PartnerTaxIdentity
{
    public static string? Normalize(string? type,string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return null;
        if(type is not ("F" or "J"))throw new CatalogValidationException("Selecione pessoa física ou jurídica antes de informar o documento.");
        var document=string.Concat(value.Trim().ToUpperInvariant().Where(c=>c is not ('.' or '/' or '-' or ' ')));
        var cpf=type=="F";
        if(document.Length!=(cpf?11:14) || document.Distinct().Count()==1 ||
            document.Where((c,i)=>cpf || i>=12).Any(c=>c is <'0' or >'9') ||
            (!cpf && document.Take(12).Any(c=>!(c is >= '0' and <= '9' or >= 'A' and <= 'Z'))))
            throw Invalid(cpf);
        for(var length=cpf?9:12;length<document.Length;length++) {
            var sum=0;var weight=2;
            for(var i=length-1;i>=0;i--) {
                sum+=(document[i]-'0')*weight;
                weight=(!cpf && weight==9)?2:weight+1;
            }
            var remainder=sum%11;var digit=remainder<2?0:11-remainder;
            if(document[length]-'0'!=digit)throw Invalid(cpf);
        }
        return document;
    }
    private static CatalogValidationException Invalid(bool cpf)=>new(cpf?"CPF inválido. Confira os 11 dígitos e seus verificadores.":"CNPJ inválido. Confira as 14 posições e seus verificadores; letras são aceitas nas 12 primeiras.");
}
