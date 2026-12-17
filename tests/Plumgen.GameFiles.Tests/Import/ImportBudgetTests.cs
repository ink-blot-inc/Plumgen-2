using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Tests.Import;

public class ImportBudgetTests
{
    private const long MiB = 1024 * 1024;
    private const int FileSize = LibMbinWorker.Limit;

    [Fact]
    public void Binary_and_converted_data_do_not_consume_the_plain_xml_allowance()
    {
        var budget = new ImportBudget(() => 16L * 1024 * MiB);
        for (long used = 0; used < ImportBudget.MaxBinaries; used += FileSize)
        {
            budget.Binary(FileSize);
        }
        for (long used = 0; used < ImportBudget.MaxObjects; used += FileSize)
        {
            budget.Objects(FileSize, FileSize / 8);
        }
        for (long used = 0; used < ImportBudget.MaxXml; used += FileSize)
        {
            budget.Xml(FileSize);
        }
        Assert.Throws<InvalidDataException>(() => budget.Binary(1));
        Assert.Throws<InvalidDataException>(() => budget.Objects(1, 1));
        Assert.Throws<InvalidDataException>(() => budget.Xml(1));
        for (long used = 0; used < ImportBudget.MaxPacked; used += FileSize)
        {
            budget.Packed(FileSize);
        }
        Assert.Throws<InvalidDataException>(() => budget.Packed(1));
    }

    [Fact]
    public void Xml_import_accepts_exactly_ten_gib_even_with_packed_objects()
    {
        var budget = new ImportBudget(() => 16L * 1024 * MiB);
        budget.Packed(FileSize);
        const long limit = 10L * 1024 * MiB;
        for (long used = 0; used < limit; used += FileSize)
        {
            budget.Xml(FileSize);
        }
        var error = Assert.Throws<InvalidDataException>(() => budget.Xml(1));
        Assert.Equal("This import exceeds 10 GiB of XML. Select fewer folders and try again.", error.Message);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(FileSize + 1)]
    [InlineData(long.MaxValue)]
    public void Individual_limits_apply_before_allocating_or_writing(long size)
    {
        var budget = new ImportBudget(() => throw new InvalidOperationException());
        Assert.Throws<InvalidDataException>(() => budget.Binary(size));
        Assert.Throws<InvalidDataException>(() => budget.Xml(size));
        Assert.Throws<InvalidDataException>(() => budget.Objects(size, FileSize));
        Assert.Throws<InvalidDataException>(() => budget.Packed(size));
    }

    [Fact]
    public void A_small_binary_cannot_expand_to_a_huge_object_list()
    {
        var budget = new ImportBudget(() => long.MaxValue);
        Assert.Throws<InvalidDataException>(() => budget.Objects(20 * MiB, 1024));
    }

    [Fact]
    public void Disk_space_is_rechecked_as_the_import_progresses()
    {
        long free = 300 * MiB;
        var budget = new ImportBudget(() => free);
        budget.Packed(8 * MiB);
        budget.Xml(8 * MiB);
        free = 256 * MiB;
        Assert.Throws<IOException>(() => budget.Xml(1));
    }

    [Fact]
    public void Packed_objects_are_bounded_and_never_selected_from_a_mod()
    {
        using var folder = new TemporaryFolder();
        string root = Directory.CreateDirectory(folder.File("BIOMES")).FullName;
        string path = Path.Combine(root, "Tree.pgobj");
        const string xml = "<Data>Tree</Data>";
        byte[] data = StagedObjects.Pack(System.Text.Encoding.UTF8.GetBytes(xml));
        File.WriteAllBytes(path, data);
        Assert.Equal("Tree", StagedObjects.Read(path).Root!.Value);
        Assert.Equal(0, ImportPlan.Scan(folder.Path, TestContext.Current.CancellationToken).SelectedCount);
        BitConverter.GetBytes(4).CopyTo(data, 0);
        File.WriteAllBytes(path, data);
        Assert.Throws<InvalidDataException>(() => StagedObjects.Read(path));
        BitConverter.GetBytes(int.MaxValue).CopyTo(data, 0);
        File.WriteAllBytes(path, data);
        Assert.Throws<InvalidDataException>(() => StagedObjects.Read(path));
    }
}
