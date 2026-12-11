namespace MarcaSegura.Mobile.Views;

/// <summary>Lays out a primary pane and a secondary pane without duplicating controls or bindings.</summary>
public sealed class AdaptiveColumns : Grid
{
    public double Breakpoint { get; set; } = 880;
    public double PrimaryWeight { get; set; } = 2;
    public double SecondaryWeight { get; set; } = 1;
    public bool SecondaryOnLeft { get; set; }
    public bool SecondaryFirstOnCompact { get; set; }

    private bool? wasWide;

    public AdaptiveColumns()
    {
        RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        ColumnDefinitions.Add(new ColumnDefinition(new GridLength(0)));
        Loaded += (_, _) => Adapt(Width);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        Adapt(width);
    }

    private void Adapt(double width)
    {
        if (Children.Count != 2)
            return;

        var wide = width >= Breakpoint;
        if (wasWide == wide)
            return;
        wasWide = wide;

        ColumnSpacing = wide ? 20 : 0;
        RowSpacing = wide ? 0 : 16;
        ColumnDefinitions[0].Width = wide
            ? new GridLength(SecondaryOnLeft ? SecondaryWeight : PrimaryWeight, GridUnitType.Star)
            : GridLength.Star;
        ColumnDefinitions[1].Width = wide
            ? new GridLength(SecondaryOnLeft ? PrimaryWeight : SecondaryWeight, GridUnitType.Star)
            : new GridLength(0);

        SetColumn((BindableObject)Children[0], wide && SecondaryOnLeft ? 1 : 0);
        SetColumn((BindableObject)Children[1], wide && !SecondaryOnLeft ? 1 : 0);
        SetRow((BindableObject)Children[0], !wide && SecondaryFirstOnCompact ? 1 : 0);
        SetRow((BindableObject)Children[1], wide || SecondaryFirstOnCompact ? 0 : 1);
    }
}
