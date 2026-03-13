using System.Collections.ObjectModel;
using Microsoft.Maui.Controls;

namespace MAUI;


public partial class PageChat : ContentPage {
    public PageChat () {
        InitializeComponent();

        UsersOnline_ListView.SelectionChanged += (obj, e) => {
            if (UsersOnline_ListView.SelectedItem != null)
                UsersAll_ListView.SelectedItem = null;
        };
        UsersAll_ListView.SelectionChanged += (obj, e) => {
            if (UsersAll_ListView.SelectedItem != null)
                UsersOnline_ListView.SelectedItem = null;
        };

        UsersOnline_ListView.ItemsSource = UsersOnlineList;
        UsersAll_ListView.ItemsSource = UsersAllList;

        Rooms_ListView.ItemsSource = RoomsList;
        Messages_ListView.ItemsSource = MessageList;

        Rooms_ListView.SelectedItem = RoomsList[0];

        Users_Button.Button_Actions();
        Send_Button.Button_Actions();

#if WINDOWS
        Microsoft.Maui.Handlers.ButtonHandler.Mapper.AppendToMapping("CustomHeight", (handler, view) =>
        {
            handler.PlatformView.MinHeight = 20; /// Reduce native minimum
        });
#endif
    }

    public ObservableCollection<item> UsersOnlineList = new ObservableCollection<item>() { new item(1), new item(1) };
    public ObservableCollection<item> UsersAllList = new ObservableCollection<item>() { new item(2), new item(2) };

    public ObservableCollection<item> RoomsList = new ObservableCollection<item>() { new item(3), new item(3) };
    public ObservableCollection<item> MessageList = new ObservableCollection<item>() { new item(4), new item(4) };


    public void Users_OnClicked (object sender, EventArgs e) {
        if (OverlayUsers.IsVisible) {
            OverlayUsers.IsVisible = false;
        } else {
            OverlayUsers.IsVisible = true;
        }
    }

    public void UsersHide (object sender, EventArgs e) {
        OverlayUsers.IsVisible = false;
    }


}


public class item (int i) {
    public int i = i;
    public override string ToString () {
        return i.ToString();
    }
}
