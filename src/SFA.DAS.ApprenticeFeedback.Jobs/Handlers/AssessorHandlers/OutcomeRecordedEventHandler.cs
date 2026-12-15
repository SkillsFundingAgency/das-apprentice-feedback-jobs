using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using NServiceBus;
using SFA.DAS.ApprenticeCommitments.Jobs.Api;
using SFA.DAS.ApprenticeFeedback.Jobs.Exceptions;
using SFA.DAS.ApprenticeFeedback.Jobs.Infrastructure.Api.Requests;
using SFA.DAS.AssessorService.Messages.Events;
using System;
using System.Threading.Tasks;

namespace SFA.DAS.ApprenticeFeedback.Jobs.Handlers.AssessorHandlers
{
    public class OutcomeRecordedEventHandler : IHandleMessages<OutcomeRecordedEvent>
    {
        private readonly IApprenticeFeedbackApi _apprenticeFeedbackApi;
        private readonly ILogger<OutcomeRecordedEventHandler> _logger;

        public OutcomeRecordedEventHandler(
            IApprenticeFeedbackApi apprenticeFeedbackApi,
            ILogger<OutcomeRecordedEventHandler> logger)
        {
            _apprenticeFeedbackApi = apprenticeFeedbackApi;
            _logger = logger;
        }

        public async Task Handle(OutcomeRecordedEvent message, IMessageHandlerContext context)
        {
            var attempt = context.MessageHeaders.TryGetValue("NServiceBus.Retries", out var retries)
                && int.TryParse(retries, out var delayedRetries)
                    ? delayedRetries + 1
                    : 1;

            _logger.LogInformation(
                "Handling OutcomeRecordedEvent {JsonMessage} with message ID {MessageId}, " +
                "apprenticeship {ApprenticeshipId}, certificate {CertificateId}, attempt {Attempt}",
                JsonConvert.SerializeObject(message),
                context.MessageId,
                message.ApprenticeshipId,
                message.CertificateId,
                attempt);

            if (message.Outcome != OutcomeType.Pass)
            {
                _logger.LogInformation(
                    "OutcomeRecordedEvent for apprenticeship {ApprenticeshipId} ignored as outcome is {Outcome}",
                    message.ApprenticeshipId,
                    message.Outcome);
                return;
            }

            try
            {
                await _apprenticeFeedbackApi.CreateOutcomeFeedbackTransaction(
                    new CreateOutcomeFeedbackTransactionRequest
                    {
                        ApprenticeshipId = message.ApprenticeshipId
                    });
            }
            catch (Exception ex) when (!context.CancellationToken.IsCancellationRequested)
            {
                _logger.LogError(
                    ex,
                    "Unable to handle OutcomeRecordedEvent {MessageId} for apprenticeship " +
                    "{ApprenticeshipId}, certificate {CertificateId}, attempt {Attempt}",
                    context.MessageId,
                    message.ApprenticeshipId,
                    message.CertificateId,
                    attempt);

                throw new OutcomeRecordedApiException(ex);
            }

            _logger.LogInformation(
                "Completed OutcomeRecordedEvent {MessageId} for apprenticeship {ApprenticeshipId} on attempt {Attempt}",
                context.MessageId,
                message.ApprenticeshipId,
                attempt);
        }
    }
}
