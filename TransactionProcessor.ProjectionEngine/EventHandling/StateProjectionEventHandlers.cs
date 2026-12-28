using TransactionProcessing.Shared.Logger;
using TransactionProcessing.UnionResults;

namespace TransactionProcessor.ProjectionEngine.EventHandling;

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using ProjectionHandler;
using TransactionProcessing.Shared.DomainDrivenDesign.EventSourcing;
using TransactionProcessing.Shared.EventStore.EventHandling;

[ExcludeFromCodeCoverage]
public class StateProjectionEventHandler<TState> : IDomainEventHandler where TState : TransactionProcessing.Shared.EventStore.ProjectionEngine.State
{
    private readonly IProjectionHandler ProjectionHandler;
    public StateProjectionEventHandler(ProjectionHandler<TState> projectionHandler) {
        this.ProjectionHandler = projectionHandler;
    }
    
    #region Methods

    public async Task<Result> Handle(IDomainEvent domainEvent,
                                     CancellationToken cancellationToken) {
        Logger.LogInformation($"|{domainEvent.EventId}|State Projection Domain Event Handler - Inside Handle {domainEvent.EventType}");
        Stopwatch sw = Stopwatch.StartNew();
        Result result = await this.ProjectionHandler.Handle(domainEvent, cancellationToken);
        sw.Stop();
        Logger.LogInformation($"|{domainEvent.EventId}|State Projection Event Handler - after Handle {domainEvent.EventType} time {sw.ElapsedMilliseconds}ms");

        return result;
    }

    #endregion
}
