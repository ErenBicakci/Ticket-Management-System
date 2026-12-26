using System.Diagnostics;
using Aryholding.Tms.GeneralService.Messaging;
using Aryholding.Tms.TicketManagement.Application.DTOs;
using Aryholding.Tms.TicketManagement.Application.Services.Implementationts;
using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Aryholding.Tms.Tests.Messaging;

public class KafkaTracePropagationTests
{
    [Fact]
    public async Task Consumer_span_continues_the_trace_started_by_the_publisher()
    {
        var consumerSpan = new TaskCompletionSource<Activity>(TaskCreationOptions.RunContinuationsAsynchronously);
        Activity? producerSpan = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Telemetry.MessagingSourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.Kind == ActivityKind.Producer) producerSpan = activity;
                if (activity.Kind == ActivityKind.Consumer) consumerSpan.TrySetResult(activity);
            }
        };
        ActivitySource.AddActivityListener(listener);

        var message = await Publish();
        await Consume(message, consumerSpan.Task);

        var span = await consumerSpan.Task;
        Assert.NotNull(producerSpan);
        Assert.Equal(producerSpan.TraceId, span.TraceId);
        Assert.Equal(producerSpan.SpanId, span.ParentSpanId);
        Assert.Equal(KafkaTicketEventPublisher.TopicName, TicketEventConsumerService.TopicName);
    }

    private static async Task<Message<string, string>> Publish()
    {
        Message<string, string>? sent = null;
        var producer = Substitute.For<IProducer<string, string>>();
        producer.ProduceAsync(Arg.Any<string>(), Arg.Do<Message<string, string>>(m => sent = m), Arg.Any<CancellationToken>())
            .Returns(new DeliveryResult<string, string>());

        await new KafkaTicketEventPublisher(producer, NullLogger<KafkaTicketEventPublisher>.Instance)
            .PublishAsync(new TicketEventMessage(Guid.NewGuid(), "CREATED", 42, "requester", "created", DateTime.UtcNow));

        Assert.Equal("42", sent!.Key);
        return sent;
    }

    private static async Task Consume(Message<string, string> message, Task processed)
    {
        var result = new ConsumeResult<string, string> { Message = message, Topic = TicketEventConsumerService.TopicName };
        var delivered = false;
        var consumer = Substitute.For<IConsumer<string, string>>();
        consumer.Consume(Arg.Any<CancellationToken>()).Returns(call =>
        {
            if (!delivered)
            {
                delivered = true;
                return result;
            }

            call.Arg<CancellationToken>().WaitHandle.WaitOne();
            throw new OperationCanceledException();
        });

        using var service = new TicketEventConsumerService(consumer, NullLogger<TicketEventConsumerService>.Instance);
        await service.StartAsync(default);
        await processed.WaitAsync(TimeSpan.FromSeconds(10));
        await service.StopAsync(default);

        consumer.Received(1).Commit(result);
    }
}
