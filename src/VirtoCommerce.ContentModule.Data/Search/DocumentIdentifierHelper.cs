using System;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using VirtoCommerce.ContentModule.Core.Model;

[assembly: InternalsVisibleTo("VirtoCommerce.ContentModule.Tests")]

namespace VirtoCommerce.ContentModule.Data.Search;

internal static class DocumentIdentifierHelper
{
    public static string GenerateId(string storeId, string contentType, ContentItem file)
    {
        // Base64 of '>', '?', '~' or a non-ASCII string can contain '+' and '/', which a search engine may refuse in a document key
        var id = Regex.Replace($"{storeId}::{contentType}::{file.RelativeUrl}", @"[>?\u007F-\uFFFF]+", x => Uri.EscapeDataString(x.Value)).Replace("~", "%7E");

        return Convert.ToBase64String(Encoding.ASCII.GetBytes(id)).Replace('=', '-');
    }

    public static (string storeId, string contentType, string relativeUrl) ParseId(string id)
    {
        var decoded = Encoding.ASCII.GetString(Convert.FromBase64String(id.Replace('-', '=')));
        var result = decoded.Split(["::"], StringSplitOptions.RemoveEmptyEntries);

        if (result.Length == 3)
        {
            return (result[0], result[1], result[2]);
        }

        return (null, null, null);
    }
}
