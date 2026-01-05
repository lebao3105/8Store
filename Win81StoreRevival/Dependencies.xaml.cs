using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Win81StoreRevival
{
    public sealed partial class Dependencies : Page
    {
        public Dependencies()
        {
            this.InitializeComponent();
        }

        // Event handler for Back to Home Page button
        private void TopAppsButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate back to MainPage.xaml
            Frame.Navigate(typeof(MainPage));
        }

        // Event handlers for the Spotlight section
        private async void Border_Tapped(object sender, TappedRoutedEventArgs e)
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri("http://wp7revival.atwebpages.com"));
        }

        private void MSNNews_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var app = new StoreApp
            {
                Id = "3",
                Name = "Cut the Rope!",
                Publisher = "Zepto Lab",
                Version = "1.2.0.23",
                DownloadUrl = "https://dankassassin368.com/Stuff/APPX/Retiled%20Project/Apptravaganza!/Cut%20The%20Rope/8.1/x86/ZeptoLabUKLimited.CutTheRope_1.2.0.43_x86__sq9zxnwrk84pj.appx",
                IconUrl = "https://is2-ssl.mzstatic.com/image/thumb/Purple2/v4/57/2e/c3/572ec341-c56a-00c6-7486-fe80c30d709c/pr_source.png/0x0ss-85.jpg",
                Description = "Literally a news app from Microsoft",
                Featured = false
            };

            Frame.Navigate(typeof(AppDetailsPage), app);
        }

        private void OTS_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var app = new StoreApp
            {
                Id = "1",
                Name = "OpenTracks Desktop",
                Publisher = "ChockingNetDude",
                Version = "0.3.0",
                DownloadUrl = "http://droidjacks4.helioho.st/OpenTracksDesktop_B3.appx",
                IconUrl = "https://icns-pl1.ls.olcdns.com//7ffea5b7ce28eff1a181946f2266535d.png",
                Description = "Your best Online Music App!",
                Featured = false
            };

            Frame.Navigate(typeof(AppDetailsPage), app);
        }

        private void Fresh_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var app = new StoreApp
            {
                Id = "70",
                Name = "Windows Phone App",
                Publisher = "Microsoft",
                Version = "2014.0.8400",
                DownloadUrl = "https://dankassassin368.com//Stuff//APPX//Windows%208.1%20APPX%20Files//Apps//Windows%20Phone%20App//wpapp.appx",
                IconUrl = "https://encrypted-tbn0.gstatic.com//images?q=tbn:ANd9GcRruPlrHDjzclLCHHSo3zsAlGGfZviV8WOwIw&s",
                Description = "Except Marketplace, other all works!",
                Featured = false
            };

            Frame.Navigate(typeof(AppDetailsPage), app);
        }

        private void Accu_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var app = new StoreApp
            {
                Id = "7",
                Name = "AccuWeather",
                Publisher = "AccuWeather",
                Version = "2.1.7.2",
                DownloadUrl = "https://dankassassin368.com//Stuff//APPX//Windows%208.1%20APPX%20Files//Apps//AccuWeather//AccuWeather.AccuWeatherforWindows8_2.1.7.2_x64__8zz2pj9h1h1d8.appx",
                IconUrl = "https://www.accuweather.com//images//components//core//base-image-color.jpg",
                Description = "Weather forecast application",
                Featured = true
            };

            Frame.Navigate(typeof(AppDetailsPage), app);
        }

        private void Border_Tapped_1(object sender, TappedRoutedEventArgs e)
        {
            Frame.Navigate(typeof(AllAppsPage));
        }
    }
}