using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql.EntityFrameworkCore.PostgreSQL;

namespace Omniport.PostgreSql.ExecutionStrategies
{
    // Throws the database's own error once retries run out, in place of RetryLimitExceededException,
    // so that a service catching DbException sees an outage whether or not retry is on.
    internal class PostgreSqlRetryStrategy : NpgsqlRetryingExecutionStrategy
    {
        public PostgreSqlRetryStrategy(
            ExecutionStrategyDependencies dependencies,
            int maxRetryCount,
            TimeSpan maxRetryDelay)
            : base(dependencies, maxRetryCount, maxRetryDelay, errorCodesToAdd: null)
        { }

        public override TResult Execute<TState, TResult>(
            TState state,
            Func<DbContext, TState, TResult> operation,
            Func<DbContext, TState, ExecutionResult<TResult>>? verifySucceeded)
        {
            try
            {
                return base.Execute(state, operation, verifySucceeded);
            }
            catch (RetryLimitExceededException retryLimitExceededException)
                when (retryLimitExceededException.InnerException is not null)
            {
                ExceptionDispatchInfo.Throw(retryLimitExceededException.InnerException);

                throw;
            }
        }

        public override async Task<TResult> ExecuteAsync<TState, TResult>(
            TState state,
            Func<DbContext, TState, CancellationToken, Task<TResult>> operation,
            Func<DbContext, TState, CancellationToken, Task<ExecutionResult<TResult>>>?
                verifySucceeded,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await base.ExecuteAsync(state, operation, verifySucceeded, cancellationToken);
            }
            catch (RetryLimitExceededException retryLimitExceededException)
                when (retryLimitExceededException.InnerException is not null)
            {
                ExceptionDispatchInfo.Throw(retryLimitExceededException.InnerException);

                throw;
            }
        }
    }
}
