using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Ofir.Web.ModelBinding;

namespace Ofir.Web.Pages;

public class StockActionEntry
{
    public Guid OperationId { get; set; }
    [ModelBinder(BinderType=typeof(InvariantQuantityBinder))] public decimal Quantity { get; set; }
    [Required(ErrorMessage="Informe o motivo."),StringLength(300)] public string Reason { get; set; }="";
}
