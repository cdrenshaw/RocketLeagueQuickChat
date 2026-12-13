using System.Windows;
using System.Windows.Controls;

namespace RocketLeagueQuickChat.UI.Views;

/// <summary>What's in the file, how it should come in, and what can't. Its buttons belong to the dialog around it.</summary>
internal sealed partial class ImportDialog : UserControl
{
    private double tallest;

    public ImportDialog() => InitializeComponent();

    /// <summary>
    /// Never less than before. The two choices can have lists of different lengths, and the dialog stays in the middle of the
    /// window, so a shorter one would move the choices away from the mouse.
    /// </summary>
    protected override Size MeasureOverride(Size constraint)
    {
        var size = base.MeasureOverride(constraint);
        tallest = Math.Max(tallest, size.Height);
        return new Size(size.Width, Math.Min(tallest, constraint.Height));
    }
}
