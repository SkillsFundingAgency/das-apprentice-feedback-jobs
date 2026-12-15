using NServiceBus;
using NServiceBus.Extensibility;
using NServiceBus.Transport;
using NUnit.Framework;
using RestEase;
using SFA.DAS.ApprenticeFeedback.Jobs.Exceptions;
using SFA.DAS.ApprenticeFeedback.Jobs.Infrastructure;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;

namespace SFA.DAS.ApprenticeFeedback.Jobs.UnitTests.Infrastructure
{
    public class OutcomeRecordedRecoverabilityPolicyTests
    {
        private const string ErrorQueue = "SFA.DAS.ApprenticeFeedback.Jobs-error";

        private readonly RecoverabilityConfig _config = new RecoverabilityConfig(
            new ImmediateConfig(5),
            new DelayedConfig(3, TimeSpan.FromSeconds(10)),
            new FailedConfig(ErrorQueue, new HashSet<Type>()));

        [TestCase(0, 48, 72)]
        [TestCase(1, 240, 360)]
        [TestCase(2, 720, 1080)]
        public void Decide_WhenApiReturnsServerError_SchedulesDelayedRetry(
            int retriesPerformed,
            int minimumDelaySeconds,
            int maximumDelaySeconds)
        {
            // Arrange
            var context = CreateErrorContext(
                CreateOutcomeApiFailure(HttpStatusCode.InternalServerError),
                retriesPerformed);

            // Act
            var result = OutcomeRecordedRecoverabilityPolicy.Decide(_config, context);

            // Assert
            Assert.That(result, Is.TypeOf<DelayedRetry>());
            var retry = (DelayedRetry)result;
            Assert.That(retry.Delay.TotalSeconds,
                Is.InRange((double)minimumDelaySeconds, (double)maximumDelaySeconds));
        }

        [TestCase(HttpStatusCode.NotFound, 0)]
        [TestCase(HttpStatusCode.InternalServerError, 3)]
        public void Decide_WhenFailureIsPermanentOrRetriesAreExhausted_MovesToErrorQueue(
            HttpStatusCode statusCode,
            int retriesPerformed)
        {
            // Arrange
            var context = CreateErrorContext(
                CreateOutcomeApiFailure(statusCode),
                retriesPerformed);

            // Act
            var result = OutcomeRecordedRecoverabilityPolicy.Decide(_config, context);

            // Assert
            Assert.That(result, Is.TypeOf<MoveToError>());
            var moveToError = (MoveToError)result;
            Assert.That(moveToError.ErrorQueue, Is.EqualTo(ErrorQueue));
        }

        [Test]
        public void Decide_WhenFailureIsFromAnotherHandler_UsesDefaultRecoverability()
        {
            // Arrange
            var context = CreateErrorContext(new InvalidOperationException());

            // Act
            var result = OutcomeRecordedRecoverabilityPolicy.Decide(_config, context);

            // Assert
            Assert.That(result, Is.TypeOf<ImmediateRetry>());
        }

        private static OutcomeRecordedApiException CreateOutcomeApiFailure(
            HttpStatusCode statusCode)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://example.test/feedbacktransaction/outcome-recorded");
            using var response = new HttpResponseMessage(statusCode);

            return new OutcomeRecordedApiException(
                new ApiException(request, response, string.Empty));
        }

        private static ErrorContext CreateErrorContext(
            Exception exception,
            int retriesPerformed = 0)
        {
            var headers = new Dictionary<string, string>();

            if (retriesPerformed > 0)
            {
                headers[Headers.DelayedRetries] = retriesPerformed.ToString();
            }

            return new ErrorContext(
                exception,
                headers,
                "message-id",
                ReadOnlyMemory<byte>.Empty,
                new TransportTransaction(),
                1,
                "receive-address",
                new ContextBag());
        }
    }
}