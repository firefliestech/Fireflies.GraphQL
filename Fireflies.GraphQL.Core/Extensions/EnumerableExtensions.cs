using System.Collections;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Tasks.Dataflow;
using Fireflies.Utility.Reflection;

namespace Fireflies.GraphQL.Core.Extensions;

public static class EnumerableExtensions {
    private static readonly ConcurrentDictionary<Type, Type?> _collectionCache = new();

    public static bool IsQueryable(this Type type) {
        return type.IsQueryable(out _);
    }

    public static bool IsCollection(this Type type, out Type elementType) {
        var realType = type.DiscardTask();
        elementType = realType;

        var cachedType = _collectionCache.GetOrAdd(type, _ => {
            if(realType.IsEnumerable(out var enumerableType) || realType.IsQueryable(out enumerableType))
                return enumerableType;

            var implementICollection = realType.GetInterfaces().FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(ICollection<>));
            return implementICollection?.GetGenericArguments()[0];
        });

        if(cachedType == null)
            return false;

        elementType = cachedType;
        return true;
    }

    public static bool IsCollection(this Type type) {
        return type.IsCollection(out _);
    }

    private static bool IsQueryable(this Type type, out Type elementType) {
        return GetElementTypeForEnumerableOf(type, out elementType, typeof(IQueryable<>), false);
    }

    private static bool IsEnumerable(this Type type, out Type elementType) {
        return GetElementTypeForEnumerableOf(type, out elementType, typeof(IEnumerable<>), true);
    }

    private static bool GetElementTypeForEnumerableOf(Type type, out Type elementType, Type lookingFor, bool checkArray) {
        elementType = type.DiscardTask();

        if(elementType.IsGenericType) {
            var typeDefinition = elementType.GetGenericTypeDefinition();

            if(typeDefinition == lookingFor) {
                elementType = GetElementType(elementType);
                return true;
            }
        }

        if(checkArray && elementType.IsArray) {
            elementType = GetElementType(elementType);
            return true;
        }

        return false;
    }

    private static Type GetElementType(this Type type) {
        return type.IsArray ? type.GetElementType()! : type.GetGenericArguments()[0];
    }

    // Sources that can be read asynchronously (e.g. Entity Framework queries) are, so the query itself observes the cancellation token
    public static async IAsyncEnumerable<object> EnumerateAsync(this IEnumerable source, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
        if(source is IAsyncEnumerable<object> asyncSource) {
            await foreach(var item in asyncSource.WithCancellation(cancellationToken).ConfigureAwait(false))
                yield return item;

            yield break;
        }

        foreach(var item in source) {
            cancellationToken.ThrowIfCancellationRequested();
            yield return item;
        }
    }

    public static Task AsyncParallelForEach<T>(this IEnumerable<T> source, Func<AsyncParallelData<T>, Task> body, int maxDegreeOfParallelism = DataflowBlockOptions.Unbounded, TaskScheduler? scheduler = null, CancellationToken cancellationToken = default) {
        return source.ToAsyncEnumerable().AsyncParallelForEach(body, maxDegreeOfParallelism, scheduler, cancellationToken);
    }

    public static async Task AsyncParallelForEach<T>(this IAsyncEnumerable<T> source, Func<AsyncParallelData<T>, Task> body, int maxDegreeOfParallelism = DataflowBlockOptions.Unbounded, TaskScheduler? scheduler = null, CancellationToken cancellationToken = default) {
        var options = new ExecutionDataflowBlockOptions {
            MaxDegreeOfParallelism = maxDegreeOfParallelism,
            // Without the token the block treats a cancelled body as done and keeps starting the remaining items
            CancellationToken = cancellationToken
        };
        if(scheduler != null)
            options.TaskScheduler = scheduler;

        var block = new ActionBlock<AsyncParallelData<T>>(body, options);

        var index = 0;
        try {
            await foreach(var item in source.WithCancellation(cancellationToken).ConfigureAwait(false)) {
                if(!block.Post(new AsyncParallelData<T>(item, index++)))
                    break;
            }
        } finally {
            block.Complete();
        }

        await block.Completion.ConfigureAwait(false);
    }
}