using Microsoft.Extensions.Logging;
using Moq;
using NServiceBus.Testing;
using NUnit.Framework;
using SFA.DAS.ApprenticeCommitments.Jobs.Api;
using SFA.DAS.ApprenticeFeedback.Jobs.Exceptions;
using SFA.DAS.ApprenticeFeedback.Jobs.Handlers.AssessorHandlers;
using SFA.DAS.ApprenticeFeedback.Jobs.Infrastructure.Api.Requests;
using SFA.DAS.AssessorService.Messages.Events;
using System;
using System.Threading.Tasks;

namespace SFA.DAS.ApprenticeFeedback.Jobs.UnitTests.Handlers
{
    [TestFixture]
    public class OutcomeRecordedEventHandlerTests
    {
        private Mock<IApprenticeFeedbackApi> _apprenticeFeedbackApi;
        private Mock<ILogger<OutcomeRecordedEventHandler>> _logger;
        private TestableMessageHandlerContext _messageHandlerContext;
        private OutcomeRecordedEventHandler _sut;

        [SetUp]
        public void SetUp()
        {
            _apprenticeFeedbackApi = new Mock<IApprenticeFeedbackApi>();
            _logger = new Mock<ILogger<OutcomeRecordedEventHandler>>();
            _messageHandlerContext = new TestableMessageHandlerContext();
            _sut = new OutcomeRecordedEventHandler(_apprenticeFeedbackApi.Object, _logger.Object);
        }

        private static OutcomeRecordedEvent CreateEvent(OutcomeType outcome) => new OutcomeRecordedEvent
        {
            ApprenticeshipId = 1159393,
            AchievementDate = DateTime.UtcNow,
            Outcome = outcome,
            StandardName = "Standard",
            CertificateId = Guid.NewGuid()
        };

        [Test]
        public async Task Handle_ShouldCreateFeedbackTransaction_WhenOutcomeIsPass()
        {
            var message = CreateEvent(OutcomeType.Pass);

            await _sut.Handle(message, _messageHandlerContext);

            _apprenticeFeedbackApi.Verify(api => api.CreateOutcomeFeedbackTransaction(
                It.Is<CreateOutcomeFeedbackTransactionRequest>(r =>
                    r.ApprenticeshipId == message.ApprenticeshipId)),
                Times.Once);
        }

        [Test]
        public async Task Handle_ShouldNotCallApi_WhenOutcomeIsFail()
        {
            await _sut.Handle(CreateEvent(OutcomeType.Fail), _messageHandlerContext);

            _apprenticeFeedbackApi.Verify(api => api.CreateOutcomeFeedbackTransaction(It.IsAny<CreateOutcomeFeedbackTransactionRequest>()), Times.Never);
        }

        [Test]
        public void Handle_WhenApiFails_WrapsTheOriginalException()
        {
            // Arrange
            var message = CreateEvent(OutcomeType.Pass);
            var apiException = new TimeoutException("The outcome API timed out.");

            _apprenticeFeedbackApi
                .Setup(api => api.CreateOutcomeFeedbackTransaction(
                    It.IsAny<CreateOutcomeFeedbackTransactionRequest>()))
                .Returns(Task.FromException(apiException));

            // Act
            var exception = Assert.ThrowsAsync<OutcomeRecordedApiException>(
                () => _sut.Handle(message, _messageHandlerContext));

            // Assert
            Assert.That(exception.InnerException, Is.SameAs(apiException));
        }
    }
}
