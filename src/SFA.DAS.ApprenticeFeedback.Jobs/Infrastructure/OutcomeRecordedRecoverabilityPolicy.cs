using NServiceBus.Transport;
using RestEase;
using SFA.DAS.ApprenticeFeedback.Jobs.Exceptions;
using System.Net;

namespace SFA.DAS.ApprenticeFeedback.Jobs.Infrastructure
{
    internal static class OutcomeRecordedRecoverabilityPolicy
    {
        private static readonly TimeSpan[] RetryDelays =
        {
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15)
        };

        public static RecoverabilityAction Decide(RecoverabilityConfig config, ErrorContext context)
        {
            if (context.Exception is not OutcomeRecordedApiException failure)
            {
                return DefaultRecoverabilityPolicy.Invoke(config, context);
            }

            var retries = context.DelayedDeliveriesPerformed;

            if (retries >= RetryDelays.Length || !IsTransient(failure.InnerException))
            {
                return RecoverabilityAction.MoveToError(config.Failed.ErrorQueue);
            }

            var jitterMultiplier = 0.8 + Random.Shared.NextDouble() * 0.4;
            return RecoverabilityAction.DelayedRetry(RetryDelays[retries] * jitterMultiplier);
        }

        private static bool IsTransient(Exception? exception)
        {
            if (exception is ApiException apiException)
            {
                return IsRetryableStatusCode(apiException.StatusCode);
            }

            if (exception is HttpRequestException httpException)
            {
                if (httpException.StatusCode.HasValue)
                {
                    return IsRetryableStatusCode(httpException.StatusCode.Value);
                }

                return true;
            }

            if (exception is TaskCanceledException cancelledException)
            {
                return cancelledException.InnerException is TimeoutException;
            }

            return exception is TimeoutException;
        }

        private static bool IsRetryableStatusCode(HttpStatusCode statusCode) =>
            statusCode is HttpStatusCode.RequestTimeout
                or HttpStatusCode.TooManyRequests
                or HttpStatusCode.InternalServerError
                or HttpStatusCode.BadGateway
                or HttpStatusCode.ServiceUnavailable
                or HttpStatusCode.GatewayTimeout;
    }
}