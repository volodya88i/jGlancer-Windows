using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace JGlancer.Design;

/// <summary>Control themes of the design system (JGStyles.axaml).</summary>
public sealed partial class JGStyles : Styles
{
    /// <summary>
    /// Tooltips sit under their control, centered, <see cref="JGMetrics.ToolTipGap"/> below it (above when the screen
    /// has no room): Avalonia puts them 20 px under the pointer, which covered the lower part of the button they name
    /// whenever the pointer was near its top. A menu item's tooltip sits to its right, not over the next item. The
    /// property belongs to <see cref="Control"/>, whose default Avalonia does not let us change: these are the types
    /// that carry tooltips.
    /// </summary>
    static JGStyles()
    {
        ToolTip.PlacementProperty.OverrideDefaultValue<TemplatedControl>(PlacementMode.Bottom);
        ToolTip.PlacementProperty.OverrideDefaultValue<TextBlock>(PlacementMode.Bottom);
        ToolTip.VerticalOffsetProperty.OverrideDefaultValue<TemplatedControl>(JGMetrics.ToolTipGap);
        ToolTip.VerticalOffsetProperty.OverrideDefaultValue<TextBlock>(JGMetrics.ToolTipGap);
        ToolTip.PlacementProperty.OverrideDefaultValue<MenuItem>(PlacementMode.Right);
        ToolTip.VerticalOffsetProperty.OverrideDefaultValue<MenuItem>(0);
    }

    public JGStyles()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
