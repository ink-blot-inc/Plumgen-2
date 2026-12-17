using CommunityToolkit.Mvvm.ComponentModel;
using Plumgen.Core.Editing;

namespace Plumgen.App.BuildBiomes;

/// <summary>updates the attribute value in place so the row stays selected after an edit.</summary>
public sealed partial class AttributeRow(PropAttribute attribute, string value) : ViewModelBase
{
    public PropAttribute Attribute { get; } = attribute;

    public string Name => Attribute.Name;

    [ObservableProperty]
    public partial string Value { get; set; } = value;
}
