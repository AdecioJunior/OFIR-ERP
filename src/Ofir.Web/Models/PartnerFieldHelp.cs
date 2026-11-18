namespace Ofir.Web.Models;

public static class PartnerFieldHelp
{
    public static FieldHelpContent Identity {get;}=new("partner-identity","Pessoa física ou jurídica",
        "Pessoa física identifica uma pessoa pelo nome completo e CPF. Pessoa jurídica identifica uma organização pela razão social e CNPJ.",
        "Identifique corretamente a contraparte sem criar outro cadastro ao alternar os papéis de fornecedor e fabricante.",
        [new("Fornecedor pessoa física","Informe nome completo; CPF é opcional nesta etapa."),new("Indústria pessoa jurídica","Informe razão social; fantasia e CNPJ são opcionais.")],
        ["O tipo de pessoa é independente dos papéis de fornecedor e fabricante.","Cadastros anteriores ficam sem tipo até serem conferidos; não deduza o tipo apenas pelo nome.","CPF/CNPJ repetido na mesma empresa é impedido, inclusive em parceiros inativos. Confira o registro existente.","A validação dos dígitos não consulta a Receita nem confirma identidade ou regularidade.","O documento fica restrito à manutenção cadastral e não é copiado para movimentos, auditoria ou seletores."]);
    public static FieldHelpContent Roles {get;}=new("partner-roles","Fornecedor e fabricante",
        "Fornecedor é quem vende ou entrega. Fabricante é quem produz. A mesma pessoa ou empresa pode exercer os dois papéis.",
        "Separe as responsabilidades para localizar a origem de um material sem confundir o distribuidor com a indústria que o produziu.",
        [new("Indústria com venda direta","Pode ser fornecedor e fabricante."),new("Distribuidor","Pode fornecer um lote produzido por outro parceiro fabricante.")],
        ["O fabricante é vinculado ao lote. O fornecedor e a referência do documento são registrados na entrada.","O mesmo lote pode chegar por fornecedores diferentes.","Parceiros são compartilhados pela empresa. Inativar impede novas associações e preserva os vínculos anteriores.","Um papel já usado não pode ser retirado pelo cadastro comum. Não crie uma duplicata para contornar essa proteção."]);
    public static FieldHelpContent Receipt {get;}=new("receipt-source","Fornecedor e documento da entrada",
        "Identificam de quem o material veio e a referência que sustenta aquela entrada. O fornecedor pode ser diferente do fabricante do lote.",
        "Permita localizar entradas do mesmo fornecedor e conferir seus lotes e documentos, sem fixar um único fornecedor para todo o lote.",
        [new("Fornecedor: Distribuidor Exemplo","Parceiro com o papel Fornecedor."),new("Documento: NF 123, série 1","Referência operacional para conferência da origem.")],
        ["As informações são opcionais: entradas internas ou origem ainda desconhecida podem não ter fornecedor.","Informe apenas a referência necessária, sem nomes de contatos ou outros dados pessoais desnecessários.","A referência não emite nem valida documento fiscal e não cria pedido ou obrigação financeira.","Após confirmar, a origem é preservada com o movimento. O estorno mantém a referência na entrada original."]);
}
