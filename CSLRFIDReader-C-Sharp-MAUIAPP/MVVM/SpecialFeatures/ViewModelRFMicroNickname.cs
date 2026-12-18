using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// The nickname of a tag: the EPC of the tag and the name that the user gave it.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross RFMicroTagNicknameViewModel
    ///   class.
    /// </summary>
    public class RFMicroTagNicknameViewModel : ObservableObject
    {
        private string _epc;
        public string EPC { get => _epc; set => SetProperty(ref _epc, value); }

        private string _nickname;
        public string Nickname { get => _nickname; set => SetProperty(ref _nickname, value); }
    }

    /// <summary>
    /// View model of the nickname list page of the Magnus S2 or S3 IC tags.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross ViewModelRFMicroNickname
    ///   class.
    /// - The list of the nicknames is shared by every page of the feature: the inventory pages
    ///   add the tags that they read to it, exactly like the legacy application did with the
    ///   static list of the legacy view model.
    /// </summary>
    public partial class ViewModelRFMicroNickname : ObservableObject
    {
        /// <summary>
        /// The nicknames of the tags, shared by the inventory pages of the feature.
        /// </summary>
        public static ObservableCollection<RFMicroTagNicknameViewModel> _TagNicknameList { get; } = new ObservableCollection<RFMicroTagNicknameViewModel>();

        /// <summary>The nicknames of the tags that are shown in the list of the page.</summary>
        public ObservableCollection<RFMicroTagNicknameViewModel> TagNicknameList => _TagNicknameList;

        #region Lifecycle

        public void OnAppearing()
        {
        }

        public void OnDisappearing()
        {
        }

        #endregion
    }
}
