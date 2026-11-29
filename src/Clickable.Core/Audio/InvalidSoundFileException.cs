using System;

namespace Clickable.Core.Audio;

/// <summary>Raised when a WAV file is malformed, unsupported, or outside the allowed size/duration.</summary>
public sealed class InvalidSoundFileException : Exception
{
    public InvalidSoundFileException()
    {
    }

    public InvalidSoundFileException(string message)
        : base(message)
    {
    }

    public InvalidSoundFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
