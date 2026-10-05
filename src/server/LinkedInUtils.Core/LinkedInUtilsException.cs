namespace LinkedInUtils.Core;

public class LinkedInUtilsException : Exception
{
    public LinkedInUtilsException(string message)
        : base(message)
    {
    }

    public LinkedInUtilsException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
