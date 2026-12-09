using System.Text;
using SIMS.Web.Services;

namespace SIMS.Tests;

public class CsvFileTests
{
    [Fact]
    public void RoundTripPreservesVietnameseQuotesCommasAndNewlines()
    {
        string[][] rows = [["Name", "Address"], ["Nguyễn \"An\"", "Hà Nội, Việt Nam\nTầng 2"]];
        using var stream = new MemoryStream(CsvFile.Write(rows));
        var actual = CsvFile.Read(stream);
        Assert.Equal(rows.Count(), actual.Count);
        Assert.Equal(rows[1], actual[1]);
    }

    [Theory]
    [InlineData("=SUM(A1)")]
    [InlineData(" +cmd")]
    [InlineData("-1+2")]
    [InlineData("@SUM(A1)")]
    public void ExportNeutralizesSpreadsheetFormulas(string value)
    {
        using var stream = new MemoryStream(CsvFile.Write(new[] { new[] { value } }));
        Assert.Equal("'" + value, CsvFile.Read(stream)[0][0]);
    }

    [Fact]
    public void ImportRejectsTooManyRows()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(string.Join("\n", Enumerable.Repeat("a,b", 5002))));
        Assert.Throws<FormatException>(() => CsvFile.Read(stream));
    }
}
