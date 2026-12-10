using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace JGlancer.Design.Tests;

public sealed class ToolTipPlacementTests
{
    [Theory]
    [InlineData(typeof(Button), PlacementMode.Bottom)]
    [InlineData(typeof(ToggleButton), PlacementMode.Bottom)]
    [InlineData(typeof(TextBox), PlacementMode.Bottom)]
    [InlineData(typeof(TextBlock), PlacementMode.Bottom)]
    [InlineData(typeof(SelectableTextBlock), PlacementMode.Bottom)]
    [InlineData(typeof(MenuItem), PlacementMode.Right)]
    public void ToolTipsSitBesideTheirControlNotUnderThePointer(Type control, PlacementMode expected)
    {
        RuntimeHelpers.RunClassConstructor(typeof(JGStyles).TypeHandle);
        Assert.Equal(expected, Default(ToolTip.PlacementProperty, control));
        Assert.Equal(expected == PlacementMode.Bottom ? JGMetrics.ToolTipGap : 0, Default(ToolTip.VerticalOffsetProperty, control));
    }

    private static T Default<T>(StyledProperty<T> property, Type control) =>
        ((StyledPropertyMetadata<T>)property.GetMetadata(control)).DefaultValue;
}
