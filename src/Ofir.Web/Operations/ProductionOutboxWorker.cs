using Ofir.Producao;
using Ofir.Infrastructure;

namespace Ofir.Web.Operations;

public sealed class ProductionOutboxWorker(ProductionOutboxService outbox,IProductionEventReceiver receiver,OutboxSettings settings,ILogger<ProductionOutboxWorker> logger,ApplicationAvailability availability):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if(!settings.Enabled)return;
        settings.Validate();
        while(!stoppingToken.IsCancellationRequested)
        {
            try
            {
                for(var count=0;count<20&&!stoppingToken.IsCancellationRequested;count++)
                {
                    if(availability.IsDraining)break;
                    var message=await outbox.ClaimAsync(settings,stoppingToken);if(message is null)break;
                    var watch=System.Diagnostics.Stopwatch.StartNew();var success=false;
                    try
                    {
                        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                        timeout.CancelAfter(TimeSpan.FromSeconds(settings.DeliveryTimeoutSeconds));
                        await receiver.ReceiveAsync(message,timeout.Token);
                        success=await outbox.AcknowledgeAsync(message,stoppingToken);
                        if(!success)logger.LogWarning("Entrega perdeu a reivindicação. Código {ErrorType}","OUTBOX_LEASE_LOST");
                    }
                    catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){throw;}
                    catch(Exception error)
                    {
                        var code=error is ProductionDeliveryException delivery?delivery.Code:error is OperationCanceledException?"DELIVERY_TIMEOUT":"DELIVERY_FAILED";
                        await outbox.FailAsync(message,settings,code,error is ProductionDeliveryException,stoppingToken);
                        logger.LogWarning("Tentativa de entrega não confirmada. Código {ErrorType}",code);
                    }
                    finally{OfirMetrics.RecordOperation("producao.outbox.entregar",success,watch.Elapsed);}
                }
            }
            catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception error){logger.LogError(error,"Falha no processamento da outbox. Código {ErrorType}","OUTBOX_WORKER_FAILED");}
            try{await Task.Delay(settings.PollMilliseconds,stoppingToken);}catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
        }
    }
}
