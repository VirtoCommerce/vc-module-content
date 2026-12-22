using System;
using VirtoCommerce.Platform.Core.Exceptions;

namespace VirtoCommerce.ContentModule.Core.Exceptions;

/// <summary>
/// A content type, store, theme or file path that does not resolve to a folder inside the content root.
/// The content API answers it with 400 (Bad Request).
/// </summary>
public class ContentPathException : PlatformException
{
    public ContentPathException(string message)
        : base(message)
    {
    }

    public ContentPathException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// A content type without a configured folder. The content API answers it with 404 (Not Found), as for a missing file.
/// </summary>
public class UnknownContentTypeException : ContentPathException
{
    public UnknownContentTypeException(string contentType)
        : base($"Unknown content type '{contentType}'.")
    {
        ContentType = contentType;
    }

    public string ContentType { get; }
}
