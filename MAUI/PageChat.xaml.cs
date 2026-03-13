using System.Collections.ObjectModel;
using Microsoft.Maui.Controls;

namespace MAUI;


public partial class PageChat : ContentPage {
    public PageChat () {
        InitializeComponent();

        UsersOnline_ListView.SelectionChanged += (sender, e) => {
            if (UsersOnline_ListView.SelectedItem != null)
                UsersAll_ListView.SelectedItem = null;
        };
        UsersAll_ListView.SelectionChanged += (sender, e) => {
            if (UsersAll_ListView.SelectedItem != null)
                UsersOnline_ListView.SelectedItem = null;
        };

        UsersOnline_ListView.ItemsSource = UsersOnlineList;
        UsersAll_ListView.ItemsSource = UsersAllList;

        Rooms_ListView.ItemsSource = RoomsList;
        Messages_ListView.ItemsSource = MessageList;

        Users_Button.Button_Actions();
        Send_Button.Button_Actions();

        Rooms_ListView.SelectedItem = RoomsList[0];

    }

    public void User_Label_RightTapped (object sender, EventArgs e) {
        var label = sender as Label;
        if (label is null) return;

        Element parent = label.Parent;
        while (parent is not null && parent is not CollectionView)
            parent = parent.Parent;

        var collection = parent as CollectionView;
        if (collection is null) return;

        collection.SelectedItem = label.BindingContext;
    }

    public void UserStartChat (object sender, EventArgs e) {
        var item = (MenuFlyoutItem)sender;
        if (item is null) return;
        var user = item.CommandParameter;
        if (user is null) return;

        Status_Label.Text = user.ToString();
    }

    public void Rooms_ListView_SelectionChanged (object sender, SelectionChangedEventArgs e) {
        var current = e.CurrentSelection.FirstOrDefault();
        if (current is null) return; 

        var item = (item)current;
        Room_Text.Text = item.ToString();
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
