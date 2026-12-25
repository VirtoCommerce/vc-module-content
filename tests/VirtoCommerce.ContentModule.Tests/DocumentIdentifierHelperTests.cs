using VirtoCommerce.ContentModule.Core.Model;
using VirtoCommerce.ContentModule.Data.Search;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Trait("Category", "Unit")]
public sealed class DocumentIdentifierHelperTests
{
    [Theory]
    [InlineData("/оплата.md", "/%D0%BE%D0%BF%D0%BB%D0%B0%D1%82%D0%B0.md")]
    [InlineData("/a~bc?de>.md", "/a%7Ebc%3Fde%3E.md")]
    public void GenerateId_WithCharactersUnsafeInBase64_KeepsTheUrlEscaped(string relativeUrl, string expectedUrl)
    {
        var id = DocumentIdentifierHelper.GenerateId("Store1", "pages", new ContentFile { RelativeUrl = relativeUrl });

        Assert.DoesNotContain('+', id);
        Assert.DoesNotContain('/', id);
        Assert.Equal(("Store1", "pages", expectedUrl), DocumentIdentifierHelper.ParseId(id));
    }
}
