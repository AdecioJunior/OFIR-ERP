using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using Ofir.Compras;

namespace Ofir.Web.Documents;

public static class PurchaseDocumentDisplay
{
    public static readonly CultureInfo Culture=CultureInfo.GetCultureInfo("pt-BR");
    public static string Decimal(decimal value)=>value.ToString("0.######",Culture);
    public static string Money(decimal value)=>value.ToString("N2",Culture);
    public static string Instant(DateTime value)=>TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value,DateTimeKind.Utc),TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).ToString("dd/MM/yyyy HH:mm",Culture)+" (Brasília)";
}

public static class PurchasePdf
{
    public static void ConfigureFonts(string webRoot)
    {
        GlobalFontSettings.FontResolver=new DocumentFonts(Path.Combine(webRoot,"fonts","documents"));
    }
    private sealed class DocumentFonts(string directory):IFontResolver
    {
        private readonly byte[] regular=File.ReadAllBytes(Path.Combine(directory,"Vera.ttf"));
        private readonly byte[] bold=File.ReadAllBytes(Path.Combine(directory,"VeraBd.ttf"));
        public FontResolverInfo ResolveTypeface(string familyName,bool isBold,bool isItalic)=>new(isBold?"OfirBold":"OfirRegular");
        public byte[] GetFont(string faceName)=>faceName=="OfirBold"?bold:regular;
    }
    public static byte[] Render(PurchasePrintable data)
    {
        var doc=new Document();var order=data.Pedido;var issuer=data.Emitente;var identity=issuer.Dados;
        doc.Info.Title=$"Pedido de compra {order.Numero:000000}";doc.Info.Author="OFIR ERP";
        doc.Info.Subject=$"Versão aprovada {order.Versao}";doc.Info.Keywords=data.Assinatura;
        var normal=doc.Styles[StyleNames.Normal]!;normal.Font.Name="OfirDocument";normal.Font.Size=9;
        normal.Font.Color=Colors.DarkSlateGray;normal.ParagraphFormat.SpaceAfter=Unit.FromPoint(5);
        var section=doc.AddSection();section.PageSetup.PageFormat=PageFormat.A4;
        section.PageSetup.LeftMargin=Unit.FromCentimeter(1.6);section.PageSetup.RightMargin=Unit.FromCentimeter(1.6);
        section.PageSetup.TopMargin=Unit.FromCentimeter(2.2);section.PageSetup.BottomMargin=Unit.FromCentimeter(1.8);
        section.PageSetup.HeaderDistance=Unit.FromCentimeter(.9);section.PageSetup.FooterDistance=Unit.FromCentimeter(.9);
        var header=section.Headers.Primary.AddParagraph($"PEDIDO DE COMPRA  {order.Numero:000000}"+(data.Cancelado?"  |  CANCELADO":""));
        header.Format.Font.Bold=true;header.Format.Font.Size=12;header.Format.Font.Color=Color.FromRgb(112,87,39);
        header.Format.Borders.Bottom.Width=Unit.FromPoint(1);header.Format.Borders.Bottom.Color=Color.FromRgb(179,149,89);header.Format.SpaceAfter=Unit.FromPoint(8);
        var footer=section.Footers.Primary.AddParagraph($"OFIR ERP  ·  Pedido {order.Numero:000000}  ·  Versão aprovada {order.Versao}  ·  Página ");
        footer.AddPageField();footer.AddText(" de ");footer.AddNumPagesField();footer.Format.Font.Size=7;footer.Format.Alignment=ParagraphAlignment.Center;
        void Heading(string text){var p=section.AddParagraph(text);p.Format.Font.Bold=true;p.Format.Font.Color=Color.FromRgb(112,87,39);p.Format.SpaceBefore=Unit.FromPoint(12);p.Format.KeepWithNext=true;}
        void Text(string text){section.AddParagraph(BreakWord(text,32));}
        if(data.Cancelado){var canceled=section.AddParagraph("CANCELADO - saldo restante encerrado. Documento histórico do pedido originalmente aprovado.");canceled.Format.Font.Bold=true;canceled.Format.Font.Color=Colors.DarkRed;}
        Heading("EMITENTE");var company=section.AddParagraph(BreakWord(issuer.RazaoSocial,32));company.Format.Font.Size=13;company.Format.Font.Bold=true;
        if(issuer.NomeFantasia is {} trade)Text(trade);
        Text(issuer.Unidade);Text("CNPJ: "+identity.CnpjFormatado+(identity.InscricaoEstadual is {} ie?"  ·  IE: "+ie:""));
        Text(string.IsNullOrEmpty(identity.Endereco)?"Endereço não informado":identity.Endereco);
        if(!string.IsNullOrEmpty(identity.Localidade))Text(identity.Localidade);
        var contacts=string.Join("  ·  ",new[]{identity.EmailComercial,identity.TelefoneComercial}.Where(x=>x is not null));if(contacts.Length>0)Text(contacts);
        if(!identity.Completo){var incomplete=section.AddParagraph("Cadastro do emitente incompleto. Confira os dados antes de compartilhar.");incomplete.Format.Font.Color=Colors.DarkRed;}
        Heading("FORNECEDOR E ENTREGA");Text(order.Fornecedor);Text("Referência: "+order.Referencia);
        Text("Previsão de entrega: "+order.Prevista.ToString("dd/MM/yyyy")+"  ·  Aprovado em "+PurchaseDocumentDisplay.Instant(data.AprovadoUtc));
        Heading("MATERIAIS");
        var table=section.AddTable();table.Rows.LeftIndent=Unit.Zero;table.Borders.Bottom.Width=.3;table.Borders.Bottom.Color=Colors.LightGray;
        table.TopPadding=Unit.FromPoint(7);table.BottomPadding=Unit.FromPoint(7);table.LeftPadding=Unit.FromPoint(4);table.RightPadding=Unit.FromPoint(4);
        foreach(var width in new[]{1.0,5.3,1.1,3.4,3.4,3.6})table.AddColumn(Unit.FromCentimeter(width));
        var titles=new[]{"Item","Material","Un.","Quantidade","Unitário (R$)","Subtotal (R$)"};
        var row=table.AddRow();row.HeadingFormat=true;row.Shading.Color=Color.FromRgb(245,241,232);row.Format.Font.Bold=true;
        row.Format.Font.Size=8;for(var i=0;i<titles.Length;i++)row[i].AddParagraph(titles[i]);
        foreach(var line in order.Itens.OrderBy(x=>x.Sequencia)){
            row=table.AddRow();row.VerticalAlignment=VerticalAlignment.Center;row.Format.Font.Size=8;
            var values=new[]{line.Sequencia.ToString(CultureInfo.InvariantCulture),BreakWord(line.Produto),BreakWord(line.Unidade,5),PurchaseDocumentDisplay.Decimal(line.Quantidade),PurchaseDocumentDisplay.Decimal(line.PrecoUnitario),PurchaseDocumentDisplay.Money(PurchaseRules.Total(line.Quantidade,line.PrecoUnitario))};
            for(var i=0;i<values.Length;i++){row[i].AddParagraph(values[i]);if(i>=3){row[i].Format.Alignment=ParagraphAlignment.Right;if(values[i].Length>16)row[i].Format.Font.Size=6.5;}}
        }
        var total=section.AddParagraph("TOTAL COMERCIAL   R$ "+PurchaseDocumentDisplay.Money(data.Total));total.Format.Font.Bold=true;total.Format.Font.Size=13;total.Format.Alignment=ParagraphAlignment.Right;total.Format.SpaceBefore=Unit.FromPoint(14);
        var note=section.AddParagraph("Total dos materiais. Frete, tributos e condições de pagamento não compõem este pedido.");note.Format.Font.Size=8;
        var provenance=section.AddParagraph($"Conteúdo comercial da versão aprovada {order.Versao}. Identificação do emitente conforme cadastro na geração em {PurchaseDocumentDisplay.Instant(data.GeradoUtc)} (empresa v{issuer.EmpresaVersao}, unidade v{issuer.UnidadeVersao}). Gerar este documento não registra envio ao fornecedor.");
        provenance.Format.Font.Size=7;provenance.Format.SpaceBefore=Unit.FromPoint(12);
        var renderer=new PdfDocumentRenderer{Document=doc};renderer.RenderDocument();
        using var stream=new MemoryStream();renderer.PdfDocument.Save(stream,false);return stream.ToArray();
    }
    // Hifens condicionais permitem quebra de palavras extensas sem truncar o conteúdo.
    private static string BreakWord(string value,int limit=18)=>string.Join(" ",value.Split(' ').Select(word=>word.Length<=limit?word:string.Join("\u00AD",Enumerable.Range(0,(word.Length+limit-1)/limit).Select(i=>word.Substring(i*limit,Math.Min(limit,word.Length-i*limit))))));
}
