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
        RoomsList.Add(new item(RoomsList.Count));
    }


    public class item (int i) {
        public int i = i;
        public override string ToString () {
            return i.ToString();
        }
    }
}
