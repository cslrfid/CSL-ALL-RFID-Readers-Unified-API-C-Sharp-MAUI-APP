using Microsoft.Maui.Controls;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Services
{
    /// <summary>
    /// Navigation of the application.
    ///
    /// Notes:
    /// - The application uses the classic NavigationPage model (the model of the legacy
    ///   Xamarin.Forms application) and not the MAUI Shell model: several screens of the
    ///   application are tabbed pages and MAUI Shell does not support TabbedPage. Using
    ///   Shell crashes on Android with
    ///   "Java.Lang.IllegalArgumentException: No view found for id ... navigationlayout_toptabs".
    /// - Every navigation of the application goes through this helper, so that the navigation
    ///   model is defined in a single place.
    /// </summary>
    public static class AppNavigation
    {
        /// <summary>
        /// The root navigation page of the application, or null when the application has no
        /// navigation page yet.
        /// </summary>
        public static NavigationPage? Root => Application.Current?.MainPage as NavigationPage;

        /// <summary>
        /// The page that the user sees at the moment.
        ///
        /// The page on the top of the navigation stack is returned, except when that page is
        /// a tabbed page: the tab that is selected in it is the page that is visible.
        /// </summary>
        public static Page? CurrentPage
        {
            get
            {
                var page = Root?.CurrentPage;

                if (page is TabbedPage tabbedPage && tabbedPage.CurrentPage != null)
                    return tabbedPage.CurrentPage;

                return page;
            }
        }

        /// <summary>
        /// Pushes a page on the navigation stack of the application.
        /// </summary>
        /// <param name="page">The page to show.</param>
        /// <returns>True when the page was pushed.</returns>
        public static async Task<bool> PushAsync(Page page)
        {
            var navigationPage = Root;

            if (navigationPage == null)
            {
                System.Diagnostics.Debug.WriteLine("Navigation error: no navigation page available.");

                return false;
            }

            await navigationPage.PushAsync(page);

            return true;
        }

        /// <summary>
        /// Removes the page on the top of the navigation stack of the application and shows
        /// the page that was below it.
        /// </summary>
        /// <returns>True when a page was removed.</returns>
        public static async Task<bool> PopAsync()
        {
            var navigationPage = Root;

            if (navigationPage == null)
            {
                System.Diagnostics.Debug.WriteLine("Navigation error: no navigation page available.");

                return false;
            }

            await navigationPage.PopAsync();

            return true;
        }
    }
}
