namespace Ofir.Web.Models;

public static class LotFieldHelp
{
    public static FieldHelpContent Number {get;}=new("lot-number","Número interno do lote",
        "Identifica um grupo de material do mesmo produto para acompanhar sua origem e movimentações.",
        "Use a identificação adotada pela empresa na etiqueta e na conferência. O mesmo lote pode existir em depósitos e filiais diferentes.",
        [new("LT-2026-001","Identificação interna sequencial."),new("MP-261116-A","Exemplo que combina uma referência de data e um sufixo.")],
        ["O número aceita até 20 caracteres, é salvo em maiúsculas e deve ser único por produto na empresa.","O lote do fabricante pode ser diferente: registre a identificação original no campo próprio.","Lotes pertencem ao produto e são compartilhados pela empresa. Cadastrar um lote não cria estoque."]);
    public static FieldHelpContent Dates {get;}=new("lot-dates","Fabricação e validade",
        "Fabricação é a data em que o material foi produzido. Validade informa até quando ele pode ser utilizado.",
        "Use as datas conferidas na etiqueta ou documentação. A validade ajuda a impedir uso de material vencido.",
        [new("Fabricação: 16/11/2026","Data de produção informada na origem."),new("Validade: 16/11/2027","O lote permanece dentro da validade até o fim desse dia.")],
        ["As datas são opcionais nesta etapa. Não informar validade não significa comprovar prazo ilimitado; confira a regra operacional do produto.","Quando ambas forem informadas, a validade não pode ser anterior à fabricação.","Corrigir datas de um lote existente exige também permissão de qualidade, pois alterar a validade pode mudar sua autorização de uso.","A conferência usa a data de Brasília. Lote vencido não permite saída livre, reserva, consumo ou nova expedição; recebimento e estorno preservam o controle físico."]);
    public static FieldHelpContent Origin {get;}=new("lot-origin","Origem e fabricante do lote",
        "Lote do fabricante é a identificação original de quem produziu o material. Fabricante é a empresa que o fabricou, que pode ser diferente de quem o vendeu.",
        "Preserve as referências da etiqueta para localizar a origem durante uma conferência ou investigação.",
        [new("Lote do fabricante: FAB-26-1178","Identificação original, mesmo que o lote interno tenha outro número."),new("Fabricante: Indústria Exemplo","Nome da empresa responsável pela fabricação.")],
        ["Os campos são opcionais: preencha somente quando a informação for conhecida e conferida.","Selecione um parceiro com o papel Fabricante. Quem vende ou entrega pode ser outro parceiro, registrado como fornecedor na entrada.","Informação textual anterior não é associada automaticamente por nome. Confira a correspondência antes de vinculá-la.","O fabricante de um lote já movimentado é preservado depois de vinculado. O cadastro não emite documento fiscal nem cria genealogia produtiva."]);
    public static FieldHelpContent Quality {get;}=new("lot-quality","Situação da qualidade do lote",
        "Representa se o lote inteiro está autorizado para uso na empresa. É diferente de bloquear uma parcela avariada em uma transferência.",
        "Controle a autorização de uso sem apagar o físico ou o histórico. Uma decisão vale para o mesmo lote em todas as unidades.",
        [new("Liberado","Uso permitido quando os cadastros estão ativos, o lote está na validade e existe quantidade disponível."),new("Em quarentena","Material aguardando avaliação; uso impedido."),new("Bloqueado","Uso suspenso por uma decisão registrada."),new("Reprovado","Material considerado inadequado; uso impedido.")],
        ["Novos lotes começam liberados, conforme a regra escolhida para esta versão.","Alterar a qualidade exige permissão própria e motivo. O histórico conserva cada mudança.","Bloquear não apaga reservas existentes, mas impede seu consumo; a liberação das reservas continua disponível.","O bloqueio integral do lote não soma quantidade ao físico nem ao bloqueado por parcela. Um lote liberado ainda pode estar vencido ou ter parcelas segregadas."]);
}
