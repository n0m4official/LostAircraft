using System.Windows.Controls;
using LostAircraft.App.ViewModels;

namespace LostAircraft.App.Views;

public partial class MainView : UserControl
{
	public MainView()
	{
		InitializeComponent();
		DataContext = new MainViewModel();
	}
}
