using System.Collections.ObjectModel;

namespace MAUI;


public partial class PageChat : ContentPage {
    public PageChat () {
        InitializeComponent();

        RoomsListView.ItemsSource = RoomsList;
        MessagesListView.ItemsSource = MessageList;

    }

    public ObservableCollection<item> RoomsList = new ObservableCollection<item>() { };
    public ObservableCollection<item> MessageList = new ObservableCollection<item>() { };


    public void Users_OnClicked (object sender, EventArgs e) {
        //RoomsList.Add(new item(RoomsList.Count));

        ToggleWindow();
    }



    Window? hiddenWindow = null;

    void ToggleWindow () {
        if (hiddenWindow == null) {
            var display = DeviceDisplay.MainDisplayInfo;
            double screenWidth = display.Width / display.Density;
            double screenHeight = display.Height / display.Density;

            double width = 400;
            double height = 600;
            hiddenWindow = new Window(new PageUsers()) {
                Width = width,
                Height = height,
                X = (screenWidth - width) / 2,
                Y = (screenHeight - height) / 2
            };

            Application.Current?.OpenWindow(hiddenWindow);
        } else {
            /*if (hiddenWindow.VisualDiagnosticsOverlay.IsVisible) {
                hiddenWindow.Visible
                Application.Current?.Windows[1].IsMinimizable
            } else {

            }*/
            /*if (hiddenWindow != null) {
                AppAction
                if (hiddenWindow.Visible)
                    hiddenWindow.sh = Visibility.Collapsed; // hide
                else
                    hiddenWindow.Visible = Visibility.Visible; // show again
            }*/
        }
    }
    

}


public class item (int i) {
    public int i = i;
    public override string ToString () {
        return i.ToString();
    }
}
