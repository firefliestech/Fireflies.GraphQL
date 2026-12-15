using Fireflies.GraphQL.Core.Json;
using Fireflies.IoC.Abstractions;
using GraphQLParser.AST;

namespace Fireflies.GraphQL.Core;

public class RequestContext : IRequestContext, IDisposable {
    private readonly CancellationTokenSource _cancellationTokenSource;

    public IConnectionContext ConnectionContext { get; internal set; }
    public IDependencyResolver DependencyResolver { get; }
    public string? Id { get; }
    public byte[]? RawRequest { get; }

    // Read once so work still winding down can use it after the source is disposed
    public CancellationToken CancellationToken { get; }

    public FragmentAccessor? FragmentAccessor { get; set; } = null!;
    public ValueAccessor? ValueAccessor { get; set; } = null!;
    public ResultJsonWriter? Writer { get; set; }
    public GraphQLDocument? Document { get; set; }

    public RequestContext(IConnectionContext connectionContext, IDependencyResolver requestLifetimeScope) {
        ConnectionContext = connectionContext;
        DependencyResolver = requestLifetimeScope;
        _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(connectionContext.CancellationToken);
        CancellationToken = _cancellationTokenSource.Token;
    }

    public RequestContext(IConnectionContext connectionContext, IDependencyResolver requestLifetimeScope, string? id, byte[]? rawRequest) : this(connectionContext, requestLifetimeScope){
        Id = id;
        RawRequest = rawRequest;
    }

    public async Task PublishResult(JsonWriter writer) {
        await ConnectionContext.Results.PublishResult(Id, writer).ConfigureAwait(false);
    }

    public void IncreaseExpectedOperations() {
        ConnectionContext.Results.IncreaseExpectedOperations();
    }

    public void Cancel() {
        try {
            _cancellationTokenSource.Cancel();
        } catch(ObjectDisposedException) {
            // The request already finished
        }
    }

    // Removes the registration on the connection token, which otherwise lives as long as the connection
    public void Dispose() {
        _cancellationTokenSource.Dispose();
    }
}