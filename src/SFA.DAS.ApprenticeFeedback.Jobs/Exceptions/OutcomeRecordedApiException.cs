namespace SFA.DAS.ApprenticeFeedback.Jobs.Exceptions
{
    public sealed class OutcomeRecordedApiException : Exception
    {
        public OutcomeRecordedApiException(Exception innerException)
            : base("The outcome feedback transaction API call failed.", innerException)
        {
        }
    }
}