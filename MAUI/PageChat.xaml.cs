using System.Collections.ObjectModel;
using Microsoft.Maui.Controls;
using MauiMenuItem = Microsoft.Maui.Controls.MenuFlyoutItem;
/*#if WINDOWS
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
#endif*/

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

        /*MenuFlyout = new Microsoft.Maui.Controls.MenuFlyout {
            new Microsoft.Maui.Controls.MenuFlyoutItem { Text = "Start chat", Command = new Command (StartChat) },
        };*/


#if WINDOWS
        Microsoft.Maui.Handlers.ButtonHandler.Mapper.AppendToMapping("CustomHeight", (handler, view) =>
        {
            handler.PlatformView.MinHeight = 0; /// Reduce native minimum
        });
#endif
    }

    Microsoft.Maui.Controls.MenuFlyout MenuFlyout;
    /*public void StartChat () {
        OverlayUsers.IsVisible = true;
    }*/
    public void UserStartChat (object sender, EventArgs e) {
        var item = (Microsoft.Maui.Controls.MenuFlyoutItem)sender;
        var user = item.CommandParameter;

        Status_Label.Text = user.ToString();
    }

    /// 
    public void Rooms_ListView_SelectionChanged (object sender, Microsoft.Maui.Controls.SelectionChangedEventArgs e) {
        var current = e.CurrentSelection.FirstOrDefault();
        if (current != null) {
            var item = (item)current;
            Room_Text.Text = item.ToString();
        }
    }



    public ObservableCollection<item> UsersOnlineList = new ObservableCollection<item>() { new item(1), new item(2) };
    public ObservableCollection<item> UsersAllList = new ObservableCollection<item>() { new item(1), new item(2) };

    public ObservableCollection<item> RoomsList = new ObservableCollection<item>() { new item(1), new item(2) };
    public ObservableCollection<item> MessageList = new ObservableCollection<item>() { new item(1), new item(2) };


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
