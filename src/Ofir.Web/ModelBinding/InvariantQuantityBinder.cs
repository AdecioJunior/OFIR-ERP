using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Ofir.Web.ModelBinding;

// input[type=number] transmite ponto decimal independentemente do idioma da máquina.
// Não aceitar agrupadores: um ponto jamais pode multiplicar a quantidade por dez/mil.
public sealed class InvariantQuantityBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var value=context.ValueProvider.GetValue(context.ModelName);
        // Listas sondam o próximo índice; campo ausente não é uma quantidade vazia enviada.
        // Obrigatoriedade e limites continuam nos contratos que realmente usam a quantidade.
        if(value==ValueProviderResult.None)return Task.CompletedTask;
        context.ModelState.SetModelValue(context.ModelName,value);
        var text=value.FirstValue?.Trim();
        var fraction=text?.IndexOf('.') ?? -1;
        if(fraction>=0 && text!.Length-fraction-1>6)
        {
            context.ModelState.TryAddModelError(context.ModelName,"Informe uma quantidade com até seis casas decimais.");
            return Task.CompletedTask;
        }
        if(value.Length==1 && decimal.TryParse(text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out var quantity))
            context.Result=ModelBindingResult.Success(quantity);
        else
            context.ModelState.TryAddModelError(context.ModelName,"Informe uma quantidade numérica válida, sem separador de milhares.");
        return Task.CompletedTask;
    }
}
