using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Views.Placeholder;

public partial class PlaceholderViewBase : UserControl
{
    public PlaceholderViewBase()
    {
        InitializeComponent();
    }

    protected void Initialize(string title, string description, object bodyContent)
    {
        TitleText.Text = title;
        DescriptionText.Text = description;
        BodyHost.Content = bodyContent;
    }
}
