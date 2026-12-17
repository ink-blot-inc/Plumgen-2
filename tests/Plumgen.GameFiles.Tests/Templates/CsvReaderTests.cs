using Plumgen.GameFiles.Templates;

namespace Plumgen.GameFiles.Tests.Templates;

public class CsvReaderTests
{
    [Fact]
    public void Splits_rows_and_values()
    {
        List<string[]> rows = CsvReader.ReadRows("a,b,c\n1,2,3");

        Assert.Equal([["a", "b", "c"], ["1", "2", "3"]], rows);
    }

    [Fact]
    public void Quoted_values_may_contain_commas_quotes_and_line_breaks()
    {
        List<string[]> rows = CsvReader.ReadRows("\"x, y\",\"say \"\"hi\"\"\",\"two\nlines\"\r\n");

        Assert.Equal(["x, y", "say \"hi\"", "two\nlines"], Assert.Single(rows));
    }

    [Fact]
    public void Empty_values_are_kept_and_empty_lines_skipped()
    {
        List<string[]> rows = CsvReader.ReadRows("a,,c\n\n1,2,\n");

        Assert.Equal([["a", "", "c"], ["1", "2", ""]], rows);
    }
}
