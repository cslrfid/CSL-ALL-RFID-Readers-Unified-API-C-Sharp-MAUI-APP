using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Models;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;

public partial class PageInventory : ContentPage
{
	private ViewModelInventory _viewModel;

	public PageInventory()
	{
		InitializeComponent();

		var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();

		_viewModel = new ViewModelInventory(dialogService);
		BindingContext = _viewModel;
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		_viewModel.OnAppearing();
	}

	protected override void OnDisappearing()
	{
		base.OnDisappearing();
		_viewModel.OnDisappearing();
	}

    /// <summary>
    /// Selects the tag that the user tapped in the list of the scanned tags: the tag is
    /// kept in the global variables, the Read/Write, the Geiger Search and the
    /// Security/Kill pages read them when they appear.
    /// </summary>
    public async void OnItemSelected(object sender, SelectedItemChangedEventArgs e)
    {
        // The event is raised again when the selection of the list is cleared.
        if (e.SelectedItem is not TagInfo item)
            return;

        await _viewModel.OnTagSelectedAsync(item);

        // The row is not kept selected: the same row can be selected again and the tag
        // that is in effect is shown below the list.
        if (sender is ListView listView)
            listView.SelectedItem = null;
    }
}
