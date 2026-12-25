using VirtoCommerce.ContentModule.Core.Model;
using VirtoCommerce.ContentModule.Data.Search;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Trait("Category", "Unit")]
public sealed class DocumentIdentifierHelperTests
{
    [Fact]
    public void GenerateId_WithNonAsciiUrl_KeepsTheUrlEscaped()
    {
        var id = DocumentIdentifierHelper.GenerateId("Store1", "pages", new ContentFile { RelativeUrl = "/оплата.md" });

        Assert.DoesNotContain('+', id);
        Assert.DoesNotContain('/', id);
        Assert.Equal(("Store1", "pages", "/%D0%BE%D0%BF%D0%BB%D0%B0%D1%82%D0%B0.md"), DocumentIdentifierHelper.ParseId(id));
    }
}
