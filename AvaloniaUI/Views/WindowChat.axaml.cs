using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using VoidNet;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using Avalonia.VisualTree;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using System.Collections.Specialized;
using System.Reflection;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using AvaloniaUI.ViewModels;
using AvaloniaUI.Views;

namespace AvaloniaUI;


public partial class WindowChat : Window {
    public WindowChat () {
        InitializeComponent();

        /// Date separators should not behave like selectable message rows:
        /// mark their containers as non-interactive so hover/selection styles
        /// never draw over the centered separator.
        Messages_ListView.ContainerPrepared += Messages_ContainerPrepared;

        /// The top bar mirrors the content columns; keep its left column in
        /// sync while the grid splitter resizes the rooms pane.
        ColumnDefinition bodyLeftColumn = Content_Blur_Target.ColumnDefinitions[0];
        ColumnDefinition topLeftColumn = Top_Bar.ColumnDefinitions[0];
        bodyLeftColumn.PropertyChanged += (_, e) => {
            if (e.Property == ColumnDefinition.WidthProperty)
                topLeftColumn.Width = bodyLeftColumn.Width;
        };

        Media_Video_Seek_Slider.ValueChanged += MediaVideoSeek_ValueChanged;
        /// Tunnel handlers with handledEventsToo so the thumb's own pointer
        /// handling cannot swallow drag start / end.
        Media_Video_Seek_Slider.AddHandler(InputElement.PointerPressedEvent, (_, _) => {
            videoSeekDragging = true;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        Media_Video_Seek_Slider.AddHandler(InputElement.PointerReleasedEvent, (_, _) => {
            EndMediaVideoSeekDrag();
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        Media_Video_Seek_Slider.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => {
            if (!videoSeekDragging) return;
            EndMediaVideoSeekDrag();
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        videoSeekTimer.Tick += (_, _) => FlushVideoSeekPreview();
        mediaVideoTimeTimer.Tick += (_, _) => UpdateMediaVideoTimeTick();
        videoVolumeSaveTimer.Tick += (_, _) => SaveMediaVideoVolume();
        mediaVideoVolumeSaved = NetClient.instance.Config.videoVolume;
        mediaVideoLastVolume = MediaVideoConfiguredVolume() > 0 ? MediaVideoConfiguredVolume() : 100;
        Media_Video_Volume_Slider.ValueChanged += MediaVideoVolume_ValueChanged;
        Media_Video_Host.PointerPressed += MediaVideoSurface_OnPressed;
        Media_Video_Panel.AddHandler(InputElement.PointerWheelChangedEvent, MediaVideoWheel_OnChanged,
            RoutingStrategies.Tunnel, handledEventsToo: true);
        Media_Video_Stage.SizeChanged += (_, _) => UpdateMediaVideoLayout();
        mediaVideoStartTimer.Tick += (_, _) => StartPendingMediaVideo();

        Resizer.AddHandler(InputElement.PointerPressedEvent, Resizer_PointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        Resizer.AddHandler(InputElement.PointerReleasedEvent, Resizer_PointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        Resizer.AddHandler(InputElement.PointerCaptureLostEvent, Resizer_PointerCaptureLost, RoutingStrategies.Tunnel, handledEventsToo: true);

        BuildSettingsPanel();
        Account_Name_Box.TextChanged += AccountText_Changed;
        Account_ColorUser_Box.TextChanged += AccountText_Changed;
        Account_ColorChat_Box.TextChanged += AccountText_Changed;
        ResetAccountPreview();
        UpdateAccountButton();

        Loaded += (s, e) => {
            this.Resize(NetClient.instance.Config.width, NetClient.instance.Config.height).Center();
            Title = NetConfig.NameChat(NetClient.instance.Config.login);

            UpdateAccountButton();

            /// The scroll viewer must be known before the first room is
            /// selected, so that selection scrolls synchronously and the
            /// very first frame is already at the bottom.
            messagesScrollViewer = Messages_ListView.FindDescendantOfType<ScrollViewer>();
            if (messagesScrollViewer is not null)
                messagesScrollViewer.ScrollChanged += Messages_ScrollChanged;
            /// No extra bottom padding under the newest message.
            Thickness listPadding = Messages_ListView.Padding;
            Messages_ListView.Padding = new Thickness(listPadding.Left, listPadding.Top, listPadding.Right, 0);

            RefreshRoomsList();
            RoomSelect(displayedRooms.FirstOrDefault() ?? NetClient.instance.Rooms.FirstOrDefault());
            Text_TextField.Focus();

            if (NetClient.instance.IsLoggedIn) HideLoadingOverlay();

            /// Seamless login: connection may already exist before the window loaded.
            if (autoLoginPending && !NetClient.instance.IsLoggedIn && NetClient.instance.Config.autoLogin &&
                NetConfig.isValidPassword(NetClient.instance.Config.password) &&
                NetClient.instance.tcpClient?.Connected == true) {
                autoLoginPending = false;
                SetLoadingText("Logging in...");
                NetClient.instance.LoginRequest();
            }
        };
        PropertyChanged += Window_PropertyChanged;
        SizeChanged += (s, e) => {
            if (Media_Overlay.IsVisible) UpdateMediaPanelSize();
            if (WindowState == WindowState.Maximized) return;
            resizeReleaseTimer.Stop();
            resizeReleaseTimer.Start();
        };
        resizeReleaseTimer.Elapsed += (s, e) => {
            Dispatcher.UIThread.Post(() => {
                if (WindowState == WindowState.Maximized) return;
                if (NetClient.instance.Config.width == (int)Width && NetClient.instance.Config.height == (int)Height)
                    return;

                NetClient.instance.Config.width = (int)Width;
                NetClient.instance.Config.height = (int)Height;
                NetClient.instance.Config.Save();
            });
        };

        UsersOnline_ListView.SelectionChanged += (_, _) => {
            if (UsersOnline_ListView.SelectedItem != null)
                UsersAll_ListView.SelectedItem = null;
        };
        UsersAll_ListView.SelectionChanged += (_, _) => {
            if (UsersAll_ListView.SelectedItem != null)
                UsersOnline_ListView.SelectedItem = null;
        };

        UsersOnline_ListView.ItemsSource = displayedOnlineUsers;
        UsersAll_ListView.ItemsSource = NetClient.instance.UsersAll;
        RefreshOnlineUsers();
        NetClient.instance.UsersOnline.CollectionChanged += Online_Changed;

        Rooms_ListView.ItemsSource = displayedRooms;
        Messages_ListView.ItemsSource = displayedMessages;
        RefreshRoomsList();
        NetClient.instance.Rooms.CollectionChanged += Rooms_Changed;
        NetClient.instance.de_Room_Updated += Room_Updated;
        NetClient.instance.de_Room_Deleted += Room_Deleted;

        /// Select the item under a right click before opening its "Start chat" menu.
        UsersOnline_ListView.AddHandler(PointerPressedEvent, Users_ListView_PointerPressed, RoutingStrategies.Tunnel);
        UsersAll_ListView.AddHandler(PointerPressedEvent, Users_ListView_PointerPressed, RoutingStrategies.Tunnel);

        /// Record the room under right click for the room context menu.
        Rooms_ListView.AddHandler(PointerPressedEvent, Rooms_ListView_PointerPressed, RoutingStrategies.Tunnel);
        Rooms_ListView.ContextRequested += Rooms_ListView_ContextRequested;

        /// Whole top strip drags the window except interactive controls.
        AddHandler(PointerPressedEvent, Window_PointerPressed, RoutingStrategies.Tunnel);

        /// Media viewer playback shortcuts (arrows / volume / space), registered
        /// as tunnel so focused sliders or buttons do not consume them first.
        AddHandler(KeyDownEvent, Window_MediaKeyDown, RoutingStrategies.Tunnel);

        /// Dialog / overlay keyboard shortcuts (Esc = cancel, Enter = accept)
        /// run in the tunnel phase so focused text boxes cannot swallow them.
        AddHandler(KeyDownEvent, Window_OverlayKeyDown, RoutingStrategies.Tunnel);

        /// Mouse back / forward buttons navigate the room history.
        AddHandler(PointerPressedEvent, Window_NavPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);

        /// Clicking anywhere outside a text field drops its keyboard focus.
        AddHandler(PointerPressedEvent, Window_PointerPressed_Unfocus, RoutingStrategies.Tunnel);

        /// Right click on a message records the message / selected text for the Copy menu.
        Messages_ListView.AddHandler(PointerPressedEvent, Messages_ListView_PointerPressed, RoutingStrategies.Tunnel);

        /// Message rows are not selectable; selecting one (e.g. right click then
        /// left click after deletions) must never scroll the virtualized list.
        Messages_ListView.SelectionChanged += (_, _) => {
            if (Messages_ListView.SelectedItem is not null)
                Messages_ListView.SelectedItem = null;
        };

        /// Drag-select message text starting anywhere on the message row, including
        /// outside the text itself.
        Messages_ListView.AddHandler(PointerPressedEvent, Messages_Select_PointerPressed, RoutingStrategies.Tunnel);
        Messages_ListView.AddHandler(PointerMovedEvent, Messages_Select_PointerMoved, RoutingStrategies.Tunnel);
        Messages_ListView.AddHandler(PointerReleasedEvent, Messages_Select_PointerReleased, RoutingStrategies.Tunnel);
        Messages_ListView.AddHandler(PointerCaptureLostEvent, Messages_Select_PointerCaptureLost, RoutingStrategies.Tunnel);

        RightPanel.AddHandler(KeyDownEvent, async (sender, e) => {
            if (e.KeyModifiers != KeyModifiers.Control || e.Key != Key.V) return;
            if (Clipboard is null) return;

            var files = await Clipboard.TryGetFilesAsync();
            if (files is null) return;

            foreach (var file in files) {
                string path = file.Path.LocalPath;
                Console.WriteLine($"Copied file path: {path}");
                Text_TextField.Text = NetConfig.command_file_embed(path);
            }
            e.Handled = true;
        }, RoutingStrategies.Tunnel);



        Status_Text.Text = string.Empty;


        /// Net
        NetClient.instance.de_Server_Message_Status += Server_Status_Received;

        NetClient.instance.de_File_Received += File_Received;
        NetClient.instance.de_File_Transfer += File_Transfer;
        VideoThumbnails.ThumbnailReady += VideoThumbnailReady;

        NetClient.instance.de_Connection_Lost += Connection_Lost;
        NetClient.instance.de_Close += DisconnectClose;

        NetClient.instance.de_Connected += Connected_AutoLogin;
        NetClient.instance.de_Login_Accepted += Login_Accepted_Event;
        NetClient.instance.de_Sync_Login_All += Sync_Logins_Changed;
        NetClient.instance.de_LoggedOut += LoggedOut;

        VoidStyle.StyleChanged += OnStyleChanged;

        if (!NetClient.instance.IsLoggedIn) ShowLoadingOverlay("Connecting...");

        Closed += (_, _) => Closed_Unsubscribe();
    }


    private void OnKeyDown (object? sender, KeyEventArgs e) {
        if (e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Left) {
            if (NavigateBack()) e.Handled = true;
            return;
        }
        if (e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Right) {
            if (NavigateForward()) e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape) {
            if (MediaOverlayAbovePanels) { CloseMediaViewer(); e.Handled = true; return; }
            if (Dialog_Overlay.IsVisible) { CloseDialog(); e.Handled = true; return; }
            if (Tabs_Overlay.IsVisible) { CloseTabsLayer(); e.Handled = true; return; }
            if (UsersOverlay.IsVisible) { CloseOverlay(UsersOverlay); e.Handled = true; return; }
            if (Media_Overlay.IsVisible) { CloseMediaViewer(); e.Handled = true; return; }
            return;
        }
        if (e.Key == Key.Enter && !Dialog_Overlay.IsVisible && !Tabs_Overlay.IsVisible &&
            !UsersOverlay.IsVisible && !Media_Overlay.IsVisible) {
            Send();
        }
    }


    System.Timers.Timer resizeReleaseTimer = new System.Timers.Timer(200) { AutoReset = false };
    private Room? selectedRoom;
    private NotifyCollectionChangedEventHandler? selectedMessagesChanged;
    private bool selectingRoom;
    private ObservableCollection<Chat_Message> displayedMessages = new();
    private readonly ObservableCollection<Room> displayedRooms = new();
    private readonly ObservableCollection<ClientInfo> displayedOnlineUsers = new();
    private ClientInfo? viewedAccount;
    private bool loadingAccount;
    private DateTime? displayedLastDate;
    private DateTime? displayedFirstDate;
    private int displayedStartRawIndex = -1;
    private bool loadingOlderMessages;
    /// Messages kept in the realized list; older history is prepended in
    /// chunks so large rooms stay responsive without re-estimating rows.
    private const int messageWindowInitial = 300;
    private const int messageWindowChunk = 200;
    private const int messageWindowContext = 100;
    private const double loadOlderThreshold = 400;
    private ScrollViewer? messagesScrollViewer;
    private int unseenMessages;
    private int firstUnseenIndex = -1;
    private int pendingCenterIndex = -1;
    private bool centerScheduled;
    private double followedOffset = -1;
    private bool programmaticScroll;

    /// Scroll anchoring across window/column resizes: either stay clamped to
    /// the end, or keep the top visible message at the same viewport offset.
    private Guid resizeAnchorGuid = Guid.Empty;
    private double resizeAnchorTop;
    private bool resizePinBottom;
    private bool resizeAnchorActive;
    private bool anchorRestoreScheduled;
    private bool scrollAtEnd = true;
    private bool settlingRoomScroll;
    private bool pinScheduled;
    private Guid pendingDirectChatGuid = Guid.Empty;

    /// Room navigation history (back / forward, mouse side buttons).
    private readonly List<Guid> navBack = new();
    private readonly List<Guid> navForward = new();
    private bool navigatingHistory;

    /// Per-room scroll position, captured when leaving a room and restored
    /// when switching back, instead of always jumping to the last message.
    private sealed class RoomScrollState {
        public bool AtEnd;
        public Guid AnchorGuid;
        public double AnchorTop;
        public double Offset;
    }
    private readonly Dictionary<Guid, RoomScrollState> roomScrollStates = new();
    private bool roomRestorePending;

    private const double RootMargin = 0;

    /// While maximized Windows extends the client area off-screen by the
    /// invisible border thickness. Pad the root accordingly so content stays
    /// inside the working area; on other platforms OffScreenMargin is zero.
    private void Window_PropertyChanged (object? sender, AvaloniaPropertyChangedEventArgs e) {
        if (e.Property == WindowStateProperty) {
            resizeReleaseTimer.Stop();
            UpdateChromeMargin();
        } else if (e.Property == OffScreenMarginProperty) {
            UpdateChromeMargin();
        }
    }

    private void UpdateChromeMargin () {
        Thickness off = default;
        if (WindowState == WindowState.Maximized) off = OffScreenMargin;
        double Safe (double value) => double.IsFinite(value) && value > 0 ? value : 0;
        Root_Grid.Margin = new Thickness(
            RootMargin + Safe(off.Left),
            RootMargin + Safe(off.Top),
            RootMargin + Safe(off.Right),
            RootMargin + Safe(off.Bottom));
    }

    private bool autoLoginPending = true;
    private bool switchingToLogin;
    private string pendingAvatar = string.Empty;

    private DispatcherTimer? loadingTimer;
    private int loadingFrame;
    private static readonly string[] loadingSpinnerFrames = { "/", "-", "\\", "|" };
    private readonly BlurEffect contentBlur = new BlurEffect { Radius = 10 };

    /// Panel overlays (Settings/Account tabs, Users, dialogs) live in the
    /// ZIndex=2 layer; the media viewer normally sits below them.
    private const int PanelOverlayLayerZIndex = 2;
    private const int MediaOverlayDefaultZIndex = 1;
    private const int MediaOverlayTopZIndex = 3;
    private bool MediaOverlayAbovePanels =>
        Media_Overlay.IsVisible &&
        Media_Overlay.GetValue(Panel.ZIndexProperty) > PanelOverlayLayerZIndex;

    private string? mediaViewerPath;
    private Bitmap? mediaViewerBitmap;
    private string mediaViewerName = string.Empty;
    private VideoPlayerSession? mediaVideoSession;
    private string? mediaVideoPath;
    private bool updatingVideoSeek;
    private bool videoSeekDragging;
    private bool updatingVideoVolume;
    private readonly DispatcherTimer videoSeekTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly DispatcherTimer mediaVideoTimeTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer videoVolumeSaveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private long mediaVideoTimeSampleMs;
    private long mediaVideoTimeSampleTick;
    private long mediaVideoTimeSampleLength = -1;
    private bool mediaVideoTimeSampleValid;
    private bool mediaVideoTimeSamplePlaying;
    /// Last position presented on the slider. Kept separately from LibVLC's
    /// coarse Time value so pausing freezes exactly where the UI was instead
    /// of jumping back (or forward) to the nearest LibVLC sample.
    private long mediaVideoDisplayMs;
    private long mediaVideoDisplayLength = -1;
    private bool mediaVideoDisplayValid;
    private long mediaVideoTimeHoldUntilTick;
    private int mediaVideoVolumeSaved = -1;
    private readonly DispatcherTimer mediaVideoStartTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private string? pendingMediaVideoPath;
    private bool mediaVideoAwaitingFirstFrame;
    private long videoSeekPendingTarget;
    private bool videoSeekPending;
    private long pendingVideoResumeMs;
    private int mediaVideoWidth = 16;
    private int mediaVideoHeight = 9;
    private readonly Dictionary<string, long> mediaVideoMemory = new(StringComparer.OrdinalIgnoreCase);
    private bool mediaVideoRepeat;
    private int mediaVideoLastVolume = 100;
    private const long mediaSeekStepMs = 5000;
    private const int mediaVolumeStep = 5;
    private bool resizerHovered;
    private bool resizerDragging;

    private Chat_Message? contextMessage;
    private string contextSelectedText = string.Empty;
    private Room? contextRoom;

    private Func<string, string?>? dialogSubmit;
    private Action? dialogAction;

    private SelectableTextBlock? activeSelectBlock;
    private SelectableTextBlock? dragSelectBlock;
    private int dragSelectAnchor;

    /// Top strip that drags the window (px from top).
    private const double dragAreaHeight = 36;

    /// How far (px) the view may be from the bottom and still follow new messages.
    private const double scrollBottomThreshold = 80;

    /// Resize only treats the view as "at the end" when it really is at the
    /// last message, not merely within the follow threshold. Allow a small
    /// tolerance for fractional layout offsets / DPI rounding.
    private const double scrollEndEpsilon = 2.0;


    private void Closed_Unsubscribe () {
        StopMediaVideo();
        FileTransfers.Clear();
        VideoThumbnails.ThumbnailReady -= VideoThumbnailReady;
        NetClient.instance.de_Server_Message_Status -= Server_Status_Received;
        NetClient.instance.de_File_Received -= File_Received;
        NetClient.instance.de_File_Transfer -= File_Transfer;

        NetClient.instance.de_Connection_Lost -= Connection_Lost;
        NetClient.instance.de_Close -= DisconnectClose;

        NetClient.instance.de_Connected -= Connected_AutoLogin;
        NetClient.instance.de_Login_Accepted -= Login_Accepted_Event;
        NetClient.instance.de_Sync_Login_All -= Sync_Logins_Changed;
        NetClient.instance.de_LoggedOut -= LoggedOut;

        VoidStyle.StyleChanged -= OnStyleChanged;

        NetClient.instance.Rooms.CollectionChanged -= Rooms_Changed;
        NetClient.instance.UsersOnline.CollectionChanged -= Online_Changed;
        NetClient.instance.de_Room_Updated -= Room_Updated;
        NetClient.instance.de_Room_Deleted -= Room_Deleted;

        if (selectedRoom is not null && selectedMessagesChanged is not null)
            selectedRoom.Messages.CollectionChanged -= selectedMessagesChanged;

        if (messagesScrollViewer is not null)
            messagesScrollViewer.ScrollChanged -= Messages_ScrollChanged;

        loadingTimer?.Stop();
        MessageStatus_CTS?.Cancel();
    }


    // ---------------------------------------------------------------- loading overlay / transitions

    private void ShowLoadingOverlay (string text) {
        Loading_Text.Text = text;
        Loading_Overlay.IsVisible = true;

        if (loadingTimer is null) {
            loadingTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
            loadingTimer.Tick += (_, _) => {
                loadingFrame = (loadingFrame + 1) % loadingSpinnerFrames.Length;
                Loading_Spinner.Text = loadingSpinnerFrames[loadingFrame];
            };
        }
        loadingFrame = 0;
        Loading_Spinner.Text = loadingSpinnerFrames[0];
        loadingTimer.Start();
    }

    private void SetLoadingText (string text) {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => SetLoadingText(text));
            return;
        }
        Loading_Text.Text = text;
    }

    private void HideLoadingOverlay () {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(HideLoadingOverlay);
            return;
        }
        loadingTimer?.Stop();
        Loading_Overlay.IsVisible = false;
    }


    private void OpenOverlay (Grid backdrop, Border panel) {
        /// Base style is the closed state (opacity 0 / scale .96). Toggle a
        /// class so the transition always starts from a clean initial frame,
        /// never flashing the previous open state for one frame.
        panel.Classes.Remove("open");
        backdrop.IsVisible = true;
        UpdateContentBlur();

        Dispatcher.UIThread.Post(() => {
            if (!backdrop.IsVisible) return;
            panel.Classes.Add("open");
        }, DispatcherPriority.Render);
    }

    private void CloseOverlay (Grid backdrop) {
        backdrop.IsVisible = false;
        foreach (Border panel in backdrop.Children.OfType<Border>())
            panel.Classes.Remove("open");
        UpdateContentBlur();
    }

    private void Messages_ContainerPrepared (object? sender, ContainerPreparedEventArgs e) {
        if (e.Container is not ListBoxItem item) return;
        item.DataContextChanged -= Messages_Container_DataContextChanged;
        item.DataContextChanged += Messages_Container_DataContextChanged;
        UpdateMessageContainer(item);
    }


    private void Messages_Container_DataContextChanged (object? sender, EventArgs e) {
        if (sender is ListBoxItem item) UpdateMessageContainer(item);
    }


    private static void UpdateMessageContainer (ListBoxItem item) {
        bool separator = item.DataContext is Chat_Message_TimeStamp;
        item.Classes.Set("dateSeparator", separator);
        item.IsHitTestVisible = !separator;
        item.Focusable = !separator;
    }


    private void UpdateContentBlur () {
        bool any = UsersOverlay.IsVisible || Tabs_Overlay.IsVisible ||
                   Media_Overlay.IsVisible || Dialog_Overlay.IsVisible;
        /// Blur the whole content region below the top bar in one pass so the
        /// blur bleeds smoothly past the frames all the way to the window edges.
        /// The wrapper is clipped 5px below the top bar, matching the top bar's
        /// own 5px margin on every side, so the panel keeps the same clean margin
        /// and stays sharp.
        Content_Blur_Target.Effect = any ? contentBlur : null;
    }

    private static void AnimateTabIn (Control panel) {
        panel.Classes.Remove("shown");
        Dispatcher.UIThread.Post(() => {
            if (panel.IsVisible) panel.Classes.Add("shown");
        }, DispatcherPriority.Render);
    }


    // ---------------------------------------------------------------- media viewer

    /// Opens an image or video inside the app overlay.
    public void OpenMediaViewer (string path, string name, bool isVideo) {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => OpenMediaViewer(path, name, isVideo));
            return;
        }
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

        StopMediaVideo();
        ResetMediaVideoPanel();
        mediaViewerPath = path;
        mediaVideoPath = isVideo ? path : null;
        mediaViewerName = string.IsNullOrEmpty(name) ? Path.GetFileName(path) : name;
        mediaViewerBitmap = null;
        Media_Name_Text.Text = mediaViewerName;
        Media_Copy_MenuItem.Header = isVideo ? "Copy video frame" : "Copy image";
        Media_Copy_MenuItem.IsEnabled = false;
        Media_OpenExternal_MenuItem.IsEnabled = true;
        Media_OpenFolder_MenuItem.IsEnabled = true;

        if (isVideo) {
            Media_Image.Source = null;
            Media_Image.IsVisible = false;
            Media_Video_Panel.IsVisible = true;
        } else {
            Media_Video_Panel.IsVisible = false;
            try {
                using FileStream file = File.OpenRead(path);
                using MemoryStream buffer = new MemoryStream();
                file.CopyTo(buffer);
                buffer.Position = 0;
                Bitmap bitmap = new Bitmap(buffer);
                mediaViewerBitmap = bitmap;
                Media_Image.Source = bitmap;
                Media_Image.IsVisible = true;
                Media_Copy_MenuItem.IsEnabled = true;
            } catch {
                Media_Image.Source = null;
                Media_Image.IsVisible = false;
                ShowMediaVideoFallback("Could not display this file.");
            }
        }
        UpdateMediaPanelSize();

        if (isVideo) PrepareMediaVideo(path);
        else OpenMediaOverlay();
    }

    /// Shows the account tab avatar in the in-app image viewer.
    public void OpenAvatarViewer (ClientInfo? info, string? base64) {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => OpenAvatarViewer(info, base64));
            return;
        }

        string name = info?.name ?? info?.login ?? NetClient.instance.Config.login ?? "Avatar";
        if (string.IsNullOrWhiteSpace(name)) name = "Avatar";

        StopMediaVideo();
        ResetMediaVideoPanel();
        mediaVideoPath = null;

        Bitmap? bitmap = Avatar.TryBitmap(base64 ?? info?.avatar);
        if (bitmap is null) {
            ClientInfo fallbackInfo = info is null
                ? new ClientInfo { avatar = base64 ?? string.Empty }
                : new ClientInfo {
                    login = info.login,
                    name = info.name,
                    colorUser = info.colorUser,
                    colorChat = info.colorChat,
                    avatar = base64 ?? info.avatar ?? string.Empty,
                };
            /// No uploaded image: render the letter fallback at a larger size.
            bitmap = Avatar.CreateBitmap(fallbackInfo, 256);
        }

        mediaViewerPath = null;
        mediaViewerName = name;
        mediaViewerBitmap = bitmap;
        Media_Name_Text.Text = $"{name} — avatar";
        Media_Image.Source = bitmap;
        Media_Image.IsVisible = bitmap is not null;
        Media_Video_Panel.IsVisible = false;
        Media_Copy_MenuItem.Header = "Copy image";
        Media_Copy_MenuItem.IsEnabled = bitmap is not null;
        Media_OpenExternal_MenuItem.IsEnabled = false;
        Media_OpenFolder_MenuItem.IsEnabled = false;
        UpdateMediaPanelSize();
        OpenMediaOverlay();
    }

    private void OpenMediaOverlay () {
        /// The avatar viewer opens from the Account tab (inside the panel
        /// overlay layer): raise the media layer above it so the image is not
        /// hidden behind the tab. Closing restores the normal layer.
        bool abovePanels = Tabs_Overlay.IsVisible || UsersOverlay.IsVisible;
        Media_Overlay.SetValue(Panel.ZIndexProperty,
            abovePanels ? MediaOverlayTopZIndex : MediaOverlayDefaultZIndex);
        OpenOverlay(Media_Overlay, Media_Panel);
    }

    private void CloseMediaViewer () {
        CloseOverlay(Media_Overlay);
        Media_Overlay.SetValue(Panel.ZIndexProperty, MediaOverlayDefaultZIndex);
        StopMediaVideo();
        mediaVideoPath = null;
        Media_Image.Source = null;
        Media_Image.Width = double.NaN;
        Media_Image.Height = double.NaN;
        mediaViewerBitmap = null;
        mediaViewerPath = null;
    }


    // ---------------------------------------------------------------- video playback

    private void ScheduleMediaVideoStart (string path) {
        mediaVideoStartTimer.Stop();
        pendingMediaVideoPath = path;
        mediaVideoStartTimer.Start();
    }


    private void StartPendingMediaVideo () {
        mediaVideoStartTimer.Stop();
        string? path = pendingMediaVideoPath;
        pendingMediaVideoPath = null;
        if (string.IsNullOrEmpty(path)) return;
        if (!Media_Overlay.IsVisible || !Media_Video_Panel.IsVisible) return;
        if (!string.Equals(mediaVideoPath, path, StringComparison.Ordinal)) return;
        VideoPlayerSession? session = mediaVideoSession;
        if (session is not null && !Media_Video_Fallback.IsVisible) {
            session.Play();
            UpdateMediaVideoState(session);
            return;
        }
        PrepareMediaVideo(path);
    }


    private void HandleMediaVideoFirstFrame (VideoPlayerSession session) {
        if (!ReferenceEquals(mediaVideoSession, session)) return;
        if (!mediaVideoAwaitingFirstFrame) return;
        string? path = mediaVideoPath;
        if (string.IsNullOrEmpty(path) || !Media_Video_Panel.IsVisible) return;
        mediaVideoAwaitingFirstFrame = false;
        Media_Copy_MenuItem.IsEnabled = true;

        /// Hold the decoded frame while the viewer opens on it, then play
        /// once the open animation has finished.
        session.Pause();
        UpdateMediaVideoState(session);
        UpdateMediaVideoLayout();
        OpenMediaOverlay();
        ScheduleMediaVideoStart(path);
    }


    private void PrepareMediaVideo (string path) {
        mediaVideoAwaitingFirstFrame = true;
        Media_Video_Host.Child = null;
        Media_Video_Host.Width = double.NaN;
        Media_Video_Host.Height = double.NaN;
        Media_Video_Host.IsVisible = true;
        Media_Video_Controls.IsVisible = true;
        Media_Video_Fallback.IsVisible = false;
        Media_Video_Time_Text.Text = "0:00 / 0:00";
        mediaVideoWidth = 16;
        mediaVideoHeight = 9;
        pendingVideoResumeMs = 0;
        SetMediaPlayIcon(playing: true);

        string pathKey = MediaVideoKey(path);
        if (mediaVideoMemory.TryGetValue(pathKey, out long memoryMs))
            pendingVideoResumeMs = Math.Max(0, memoryMs);

        VideoPlayerSession session = new VideoPlayerSession();
        int startVolume = MediaVideoConfiguredVolume();
        session.Volume = startVolume;
        if (startVolume > 0) mediaVideoLastVolume = startVolume;
        session.PlayingChanged += () => {
            if (Dispatcher.UIThread.CheckAccess()) UpdateMediaVideoState(session);
            else Dispatcher.UIThread.Post(() => UpdateMediaVideoState(session));
        };
        session.TimeChanged += () => {
            if (Dispatcher.UIThread.CheckAccess()) UpdateMediaVideoTime(session);
            else Dispatcher.UIThread.Post(() => UpdateMediaVideoTime(session));
        };
        session.FirstFrameReady += () => {
            if (Dispatcher.UIThread.CheckAccess()) HandleMediaVideoFirstFrame(session);
            else Dispatcher.UIThread.Post(() => HandleMediaVideoFirstFrame(session));
        };
        session.VideoSizeChanged += (width, height) => {
            Dispatcher.UIThread.Post(() => {
                if (!ReferenceEquals(mediaVideoSession, session)) return;
                if (width < 2 || height < 2) return;
                /// LibVLC re-negotiates the decoded output format right after
                /// a (re)start: e.g. a 1080p stream is first reported as
                /// 1920x1088 and then 1920x1090, which after downscaling
                /// differs by a pixel or two. Treat those tiny changes as the
                /// same video, otherwise the panel resizes for a frame.
                bool sameVideo = mediaVideoWidth >= 2 && mediaVideoHeight >= 2
                    && Math.Abs(width - mediaVideoWidth) <= Math.Max(4, mediaVideoWidth / 200)
                    && Math.Abs(height - mediaVideoHeight) <= Math.Max(4, mediaVideoHeight / 200);
                if (sameVideo) return;
                mediaVideoWidth = width;
                mediaVideoHeight = height;
                UpdateMediaVideoLayout();
            });
        };
        session.Failed += message => {
            Dispatcher.UIThread.Post(() => {
                if (!ReferenceEquals(mediaVideoSession, session)) return;
                bool awaitingOpen = mediaVideoAwaitingFirstFrame;
                ShowMediaVideoFallback(string.IsNullOrWhiteSpace(message)
                    ? "In-app video playback is not available."
                    : "In-app video playback failed: " + message);
                if (awaitingOpen && Media_Video_Panel.IsVisible) OpenMediaOverlay();
            });
        };
        session.Ended += () => {
            if (Dispatcher.UIThread.CheckAccess()) HandleMediaVideoEnded(session);
            else Dispatcher.UIThread.Post(() => HandleMediaVideoEnded(session));
        };

        mediaVideoTimeSampleValid = false;
        mediaVideoTimeSamplePlaying = false;
        mediaVideoTimeSampleLength = -1;
        mediaVideoDisplayValid = false;
        mediaVideoDisplayLength = -1;
        mediaVideoSession = session;
        Media_Video_Host.Child = session.Surface;
        UpdateMediaRepeatUi();

        if (!session.Initialize(path, out string? error)) {
            mediaVideoAwaitingFirstFrame = false;
            ShowMediaVideoFallback(string.IsNullOrWhiteSpace(error)
                ? "In-app video playback is not available."
                : "In-app video playback is not available: " + error);
            OpenMediaOverlay();
            return;
        }

        mediaVideoTimeTimer.Start();
        SyncMediaVolume(session);
        UpdateMediaVideoState(session);
        UpdateMediaVideoTime(session);
        Dispatcher.UIThread.Post(UpdateMediaVideoLayout, DispatcherPriority.Loaded);
    }


    private static string MediaVideoKey (string path) {
        try { return Path.GetFullPath(path); } catch { return path; }
    }


    private const double MediaVideoChromeHeight = 82; // padding (10+10) + controls 24 + inner gap 6 + title gap 4 + title 28
    private const double MediaImageChromeHeight = 52; // padding (10+10) + title gap 4 + title 28
    private const double MediaVideoChromeWidth = 20;  // horizontal padding (10+10)


    private void UpdateMediaPanelSize () {
        if (!Media_Video_Panel.IsVisible && !(Media_Image.IsVisible && mediaViewerBitmap is not null)) {
            Media_Panel.Width = double.NaN;
            Media_Panel.Height = double.NaN;
            Media_Panel.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            Media_Panel.Margin = new Thickness(30);
            Media_Panel.Padding = new Thickness(10);
            Media_Image.Width = double.NaN;
            Media_Image.Height = double.NaN;
            return;
        }
        double availWidth = Bounds.Width > 0 ? Bounds.Width : ClientSize.Width;
        double availHeight = Bounds.Height > 0 ? Bounds.Height : ClientSize.Height;
        if (availWidth < 10 || availHeight < 10) return;

        /// The media tab (picture, optional controls and title) must fit inside
        /// roughly 80% of the window, and inside the overlay after its header
        /// offset and margins. The overlay starts 40px below the top and the
        /// panel keeps 30px margins, so 100px are unavailable vertically.
        double maxPanelWidth = Math.Min(Math.Round(availWidth * 0.8), availWidth - 60);
        double maxPanelHeight = Math.Min(Math.Round(availHeight * 0.8), availHeight - 100);
        if (maxPanelWidth < 120) maxPanelWidth = Math.Max(120, availWidth - 10);
        if (maxPanelHeight < 120) maxPanelHeight = Math.Max(60, availHeight - 100);

        /// Center the viewer in the content area, like the other tabs.
        Media_Panel.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        Media_Panel.Margin = new Thickness(30);
        Media_Panel.Padding = new Thickness(10);

        if (!Media_Video_Panel.IsVisible) {
            /// Image viewer: resize with the window exactly like the video tab,
            /// keeping the image aspect ratio. Like video, images scale up to
            /// fill the ~80% viewer area instead of staying at their natural size.
            Bitmap bitmap = mediaViewerBitmap!;
            double naturalWidth = bitmap.PixelSize.Width;
            double naturalHeight = bitmap.PixelSize.Height;
            if (naturalWidth < 1 || naturalHeight < 1) return;
            double maxImageWidth = Math.Max(2, maxPanelWidth - MediaVideoChromeWidth);
            double maxImageHeight = Math.Max(2, maxPanelHeight - MediaImageChromeHeight);
            double scale = Math.Min(maxImageWidth / naturalWidth, maxImageHeight / naturalHeight);
            double imageWidth = Math.Max(1, Math.Round(naturalWidth * scale));
            double imageHeight = Math.Max(1, Math.Round(naturalHeight * scale));
            if (imageWidth > maxImageWidth) imageWidth = Math.Max(1, Math.Floor(maxImageWidth));
            if (imageHeight > maxImageHeight) imageHeight = Math.Max(1, Math.Floor(maxImageHeight));
            Media_Image.Width = imageWidth;
            Media_Image.Height = imageHeight;
            Media_Panel.Width = Math.Max(240, imageWidth + MediaVideoChromeWidth);
            Media_Panel.Height = double.NaN;
            return;
        }

        if (Media_Video_Fallback.IsVisible) {
            Media_Video_Host.Width = double.NaN;
            Media_Video_Host.Height = double.NaN;
            Media_Panel.Width = Math.Min(420, maxPanelWidth);
            Media_Panel.Height = double.NaN;
            return;
        }

        /// Size the picture to the largest area the tab leaves for it, keeping
        /// the video aspect ratio. The panel then hugs the picture exactly:
        /// controls and title sit directly underneath, same width, no slack.
        double maxVideoWidth = Math.Max(2, maxPanelWidth - MediaVideoChromeWidth);
        double maxVideoHeight = Math.Max(2, maxPanelHeight - MediaVideoChromeHeight);
        double aspect = mediaVideoWidth >= 2 && mediaVideoHeight >= 2
            ? (double)mediaVideoWidth / mediaVideoHeight
            : 16.0 / 9.0;
        double videoWidth = maxVideoWidth;
        double videoHeight = videoWidth / aspect;
        if (videoHeight > maxVideoHeight) {
            videoHeight = maxVideoHeight;
            videoWidth = videoHeight * aspect;
        }
        videoWidth = Math.Max(2, Math.Round(videoWidth));
        videoHeight = Math.Max(2, Math.Round(videoHeight));
        if (videoWidth > maxVideoWidth) videoWidth = Math.Max(2, Math.Floor(maxVideoWidth));
        if (videoHeight > maxVideoHeight) videoHeight = Math.Max(2, Math.Floor(maxVideoHeight));

        Media_Video_Host.Width = videoWidth;
        Media_Video_Host.Height = videoHeight;
        Media_Panel.Width = videoWidth + MediaVideoChromeWidth;
        Media_Panel.Height = double.NaN;
    }


    private void UpdateMediaVideoLayout () {
        if (!Media_Video_Panel.IsVisible || Media_Video_Fallback.IsVisible) return;
        UpdateMediaPanelSize();
    }


    private void Window_OverlayKeyDown (object? sender, KeyEventArgs e) {
        if (e.Key == Key.Escape) {
            if (MediaOverlayAbovePanels) { CloseMediaViewer(); e.Handled = true; return; }
            if (Dialog_Overlay.IsVisible) { CloseDialog(); e.Handled = true; return; }
            if (Tabs_Overlay.IsVisible) { CloseTabsLayer(); e.Handled = true; return; }
            if (UsersOverlay.IsVisible) { CloseOverlay(UsersOverlay); e.Handled = true; return; }
            if (Media_Overlay.IsVisible) { CloseMediaViewer(); e.Handled = true; return; }
            return;
        }

        if (e.Key != Key.Enter) return;

        if (Dialog_Overlay.IsVisible) {
            if (dialogSubmit is not null) {
                bool confirm = e.Source is not TextBox input ||
                    !input.AcceptsReturn || e.KeyModifiers.HasFlag(KeyModifiers.Control);
                if (!confirm) return;
                e.Handled = true;
                DialogConfirm_OnClicked(sender, new RoutedEventArgs());
            } else if (dialogAction is not null) {
                e.Handled = true;
                DialogConfirm_OnClicked(sender, new RoutedEventArgs());
            }
            return;
        }

        if (Tabs_Overlay.IsVisible && Account_Tab.IsVisible &&
            e.KeyModifiers == KeyModifiers.None && IsTextInputSource(e.Source)) {
            e.Handled = true;
            AccountSave_OnClicked(sender, new RoutedEventArgs());
        }
    }


    private static bool IsTextInputSource (object? source) {
        if (source is not Visual visual) return false;
        return visual is TextBox || visual.FindAncestorOfType<TextBox>() is not null;
    }


    private void SetMediaPlayIcon (bool playing) {
        Media_Video_Play_Icon.IsVisible = !playing;
        Media_Video_Pause_Icon.IsVisible = playing;
    }


    private void Window_MediaKeyDown (object? sender, KeyEventArgs e) {
        if (!Media_Overlay.IsVisible || Tabs_Overlay.IsVisible || UsersOverlay.IsVisible ||
            Dialog_Overlay.IsVisible || e.KeyModifiers != KeyModifiers.None) return;
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null || Media_Video_Fallback.IsVisible) return;

        switch (e.Key) {
            case Key.Left:
                SeekMediaBy(session, -mediaSeekStepMs);
                e.Handled = true;
                break;
            case Key.Right:
                SeekMediaBy(session, mediaSeekStepMs);
                e.Handled = true;
                break;
            case Key.Up:
                AdjustMediaVolume(session, mediaVolumeStep);
                e.Handled = true;
                break;
            case Key.Down:
                AdjustMediaVolume(session, -mediaVolumeStep);
                e.Handled = true;
                break;
            case Key.Space:
                session.TogglePlayPause();
                UpdateMediaVideoState(session);
                e.Handled = true;
                break;
        }
    }


    private void SeekMediaBy (VideoPlayerSession session, long deltaMilliseconds) {
        if (!ReferenceEquals(mediaVideoSession, session)) return;
        long length = session.Length;
        bool ended = session.HasEnded;
        long current = ended ? length : session.Time;
        long target = current + deltaMilliseconds;
        if (length > 0) target = Math.Clamp(target, 0, length);
        else target = Math.Max(0, target);
        if (ended && target >= length) return;

        session.Time = target;
        ResetMediaVideoTimeSample(target);
        updatingVideoSeek = true;
        try {
            Media_Video_Seek_Slider.Maximum = Math.Max(1, length);
            Media_Video_Seek_Slider.Value = Math.Clamp(target, 0, Math.Max(1, length));
        } finally {
            updatingVideoSeek = false;
        }
        Media_Video_Time_Text.Text = $"{FormatMediaTime(target)} / {FormatMediaTime(length)}";
    }


    private static int MediaVideoConfiguredVolume () {
        Config? config = NetClient.instance.Config;
        int value = config is null ? 100 : config.videoVolume;
        return Math.Clamp(value, 0, 100);
    }


    private void RememberMediaVideoVolume (int value) {
        value = Math.Clamp(value, 0, 100);
        if (value > 0) mediaVideoLastVolume = value;
        Config? config = NetClient.instance.Config;
        if (config is null || config.videoVolume == value) return;
        config.videoVolume = value;
        videoVolumeSaveTimer.Stop();
        videoVolumeSaveTimer.Start();
    }


    private void SaveMediaVideoVolume () {
        videoVolumeSaveTimer.Stop();
        Config? config = NetClient.instance.Config;
        if (config is null) return;
        int current = Math.Clamp(config.videoVolume, 0, 100);
        if (current == mediaVideoVolumeSaved) return;
        config.videoVolume = current;
        config.Save();
        mediaVideoVolumeSaved = current;
    }


    private void SetMediaVolume (VideoPlayerSession session, int value) {
        value = Math.Clamp(value, 0, 100);
        if (value > 0) mediaVideoLastVolume = value;
        if (session.Volume != value) session.Volume = value;
        RememberMediaVideoVolume(value);
        updatingVideoVolume = true;
        try {
            Media_Video_Volume_Slider.Value = value;
        } finally {
            updatingVideoVolume = false;
        }
        UpdateMediaVolumeUi(value);
    }


    private void UpdateMediaVolumeUi (int volume) {
        bool muted = volume <= 0;
        Media_Video_Volume_Wave_Path.IsVisible = !muted;
        Media_Video_Volume_Mute_Path.IsVisible = muted;
    }


    private void AdjustMediaVolume (VideoPlayerSession session, int delta) {
        if (!ReferenceEquals(mediaVideoSession, session)) return;
        SetMediaVolume(session, session.Volume + delta);
    }


    private void SyncMediaVolume (VideoPlayerSession session) {
        int value = Math.Clamp(session.Volume, 0, 100);
        if (value > 0) mediaVideoLastVolume = value;
        RememberMediaVideoVolume(value);
        updatingVideoVolume = true;
        try {
            Media_Video_Volume_Slider.Value = value;
        } finally {
            updatingVideoVolume = false;
        }
        UpdateMediaVolumeUi(value);
    }


    private void MediaVideoVolume_ValueChanged (object? sender, RangeBaseValueChangedEventArgs e) {
        if (updatingVideoVolume) return;
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null) return;
        int value = Math.Clamp((int)Math.Round(e.NewValue), 0, 100);
        if (session.Volume != value) session.Volume = value;
        RememberMediaVideoVolume(value);
        UpdateMediaVolumeUi(value);
    }


    private void MediaVideoMute_OnClicked (object? sender, RoutedEventArgs e) {
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null) return;
        if (session.Volume > 0) {
            mediaVideoLastVolume = session.Volume;
            SetMediaVolume(session, 0);
        } else {
            SetMediaVolume(session, mediaVideoLastVolume > 0 ? mediaVideoLastVolume : 100);
        }
    }


    private void UpdateMediaRepeatUi () {
        Media_Video_Repeat_Button.Classes.Set("active", mediaVideoRepeat);
    }


    private void MediaVideoRepeat_OnClicked (object? sender, RoutedEventArgs e) {
        mediaVideoRepeat = !mediaVideoRepeat;
        UpdateMediaRepeatUi();
        VideoPlayerSession? session = mediaVideoSession;
        if (mediaVideoRepeat && session is not null && session.HasEnded) {
            session.Play();
            UpdateMediaVideoState(session);
        }
    }


    private void HandleMediaVideoEnded (VideoPlayerSession session) {
        if (!ReferenceEquals(mediaVideoSession, session)) return;
        if (mediaVideoRepeat) {
            session.Play();
            UpdateMediaVideoState(session);
            return;
        }
        SetMediaPlayIcon(playing: false);
        UpdateMediaVideoTime(session);
    }


    private void MediaVideoSurface_OnPressed (object? sender, PointerPressedEventArgs e) {
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null || Media_Video_Fallback.IsVisible) return;
        if (!e.GetCurrentPoint(Media_Video_Host).Properties.IsLeftButtonPressed) return;
        session.TogglePlayPause();
        UpdateMediaVideoState(session);
        e.Handled = true;
    }


    private void MediaVideoWheel_OnChanged (object? sender, PointerWheelEventArgs e) {
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null || Media_Video_Fallback.IsVisible) return;
        if (Math.Abs(e.Delta.Y) < 0.01) return;
        AdjustMediaVolume(session, e.Delta.Y > 0 ? mediaVolumeStep : -mediaVolumeStep);
        e.Handled = true;
    }


    private void UpdateMediaVideoState (VideoPlayerSession session) {
        if (!ReferenceEquals(mediaVideoSession, session)) return;
        bool playing = session.IsPlaying;
        if (playing != mediaVideoTimeSamplePlaying) {
            mediaVideoTimeSamplePlaying = playing;
            if (playing) {
                /// Resume from the position shown when paused, and hold it
                /// briefly while LibVLC catches up to the new sample.
                long resume = mediaVideoDisplayValid ? mediaVideoDisplayMs : session.Time;
                ResetMediaVideoTimeSample(resume);
            }
        }
        SetMediaPlayIcon(playing);
        if (!playing) UpdateMediaVideoTime(session);
    }


    private static long MediaVideoNowTick () => System.Diagnostics.Stopwatch.GetTimestamp();

    private void ResetMediaVideoTimeSample (long timeMs) {
        timeMs = Math.Max(0, timeMs);
        long now = MediaVideoNowTick();
        mediaVideoTimeSampleMs = timeMs;
        mediaVideoTimeSampleTick = now;
        mediaVideoTimeSampleLength = -1;
        mediaVideoTimeSampleValid = true;
        mediaVideoDisplayMs = timeMs;
        mediaVideoDisplayLength = -1;
        mediaVideoDisplayValid = true;
        /// Keep the explicitly requested position on screen while LibVLC's
        /// own Time property catches up after a seek or resume.
        mediaVideoTimeHoldUntilTick = now + (long)(System.Diagnostics.Stopwatch.Frequency * 0.35);
    }


    private void TryApplyPendingVideoResume (VideoPlayerSession session) {
        if (pendingVideoResumeMs <= 0) return;
        long length = session.Length;
        if (length <= 0) return;
        long target = Math.Min(pendingVideoResumeMs, Math.Max(0, length - 1000));
        pendingVideoResumeMs = 0;
        if (target > 0) {
            session.Time = target;
            ResetMediaVideoTimeSample(target);
        }
    }


    private void UpdateMediaVideoTimeTick () {
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null || Media_Video_Fallback.IsVisible || videoSeekDragging) return;
        if (!Media_Overlay.IsVisible || !session.IsPlaying) return;
        UpdateMediaVideoTime(session);
    }


    private void UpdateMediaVideoTime (VideoPlayerSession session) {
        if (!ReferenceEquals(mediaVideoSession, session)) return;
        TryApplyPendingVideoResume(session);
        long length = session.Length;
        bool ended = session.HasEnded;
        long rawTime = ended ? length : session.Time;
        if (rawTime < 0) rawTime = 0;
        long now = MediaVideoNowTick();
        bool playing = session.IsPlaying && !ended;
        if (!mediaVideoTimeSampleValid || rawTime != mediaVideoTimeSampleMs ||
            length != mediaVideoTimeSampleLength) {
            mediaVideoTimeSampleMs = rawTime;
            mediaVideoTimeSampleLength = length;
            mediaVideoTimeSampleTick = now;
            mediaVideoTimeSampleValid = true;
        }

        bool displayMatches = mediaVideoDisplayValid &&
            (mediaVideoDisplayLength < 0 || mediaVideoDisplayLength == length);
        long time = rawTime;
        if (ended) {
            time = length;
        } else if (displayMatches && (now <= mediaVideoTimeHoldUntilTick || !playing)) {
            /// Paused (or settling a seek/resume): keep the exact position
            /// that was already on the slider, never snap to a stale sample.
            time = mediaVideoDisplayMs;
        } else if (playing && length > 0 && !videoSeekDragging) {
            double elapsedMs = (now - mediaVideoTimeSampleTick) * 1000.0 /
                System.Diagnostics.Stopwatch.Frequency;
            long predicted = rawTime;
            if (elapsedMs > 0) {
                predicted = rawTime + (long)Math.Round(Math.Min(elapsedMs, 500.0));
                /// Do not extrapolate into the last stretch: LibVLC stops
                /// updating Time shortly before EndReached, and predicting
                /// forward there made the slider appear parked at the end
                /// while the final audio still played.
                long endGuard = Math.Min(400, Math.Max(0, length / 4));
                if (predicted >= length - endGuard) predicted = rawTime;
            }
            time = Math.Clamp(predicted, rawTime, length);
            /// Hide sub-sample jitter when LibVLC reports the next coarse
            /// timestamp slightly behind the smooth position.
            if (displayMatches && time < mediaVideoDisplayMs &&
                mediaVideoDisplayMs - time < 1000 && mediaVideoDisplayMs <= length) {
                time = mediaVideoDisplayMs;
            }
        }
        mediaVideoDisplayMs = Math.Clamp(time, 0, Math.Max(0, length));
        mediaVideoDisplayLength = length;
        mediaVideoDisplayValid = true;

        double maximum = Math.Max(1, length);
        updatingVideoSeek = true;
        try {
            Media_Video_Seek_Slider.Maximum = maximum;
            if (!videoSeekDragging)
                Media_Video_Seek_Slider.Value = ended ? maximum : Math.Clamp(time, 0, maximum);
        } finally {
            updatingVideoSeek = false;
        }
        long shown = videoSeekDragging ? (long)Media_Video_Seek_Slider.Value : time;
        Media_Video_Time_Text.Text = $"{FormatMediaTime(shown)} / {FormatMediaTime(length)}";
    }


    private static string FormatMediaTime (long milliseconds) {
        if (milliseconds < 0) milliseconds = 0;
        long totalSeconds = milliseconds / 1000;
        long hours = totalSeconds / 3600;
        long minutes = (totalSeconds % 3600) / 60;
        long seconds = totalSeconds % 60;
        return hours > 0
            ? $"{hours}:{minutes:00}:{seconds:00}"
            : $"{minutes}:{seconds:00}";
    }


    private void EndMediaVideoSeekDrag () {
        if (!videoSeekDragging) return;
        videoSeekDragging = false;
        videoSeekTimer.Stop();
        videoSeekPending = false;
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null) return;
        long target = (long)Math.Max(0, Media_Video_Seek_Slider.Value);
        long length = session.Length;
        if (length > 0) target = Math.Min(target, length);
        session.Time = target;
        ResetMediaVideoTimeSample(target);
        UpdateMediaVideoTime(session);
    }


    private void MediaVideoSeek_ValueChanged (object? sender, RangeBaseValueChangedEventArgs e) {
        if (updatingVideoSeek) return;
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null) return;
        long target = (long)Math.Max(0, e.NewValue);
        long length = session.Length;
        if (length > 0) target = Math.Min(target, length);
        Media_Video_Time_Text.Text = $"{FormatMediaTime(target)} / {FormatMediaTime(length)}";

        if (videoSeekDragging) {
            /// Coalesce rapid drag updates into periodic keyframe seeks so
            /// the preview frame keeps up with the handle.
            videoSeekPendingTarget = target;
            videoSeekPending = true;
            if (!videoSeekTimer.IsEnabled) videoSeekTimer.Start();
            return;
        }

        videoSeekPending = false;
        videoSeekTimer.Stop();
        session.Time = target;
        ResetMediaVideoTimeSample(target);
    }


    private void FlushVideoSeekPreview () {
        VideoPlayerSession? session = mediaVideoSession;
        if (!videoSeekDragging || session is null) {
            videoSeekTimer.Stop();
            videoSeekPending = false;
            return;
        }
        if (!videoSeekPending) {
            videoSeekTimer.Stop();
            return;
        }
        videoSeekPending = false;
        session.SeekPreview(videoSeekPendingTarget);
    }


    private void MediaVideoPlayPause_OnClicked (object? sender, RoutedEventArgs e) {
        VideoPlayerSession? session = mediaVideoSession;
        if (session is null) return;
        session.TogglePlayPause();
        UpdateMediaVideoState(session);
    }


    private void ResetMediaVideoPanel () {
        Media_Video_Host.Child = null;
        Media_Video_Host.IsVisible = true;
        Media_Video_Controls.IsVisible = true;
        Media_Video_Fallback.IsVisible = false;
        Media_Video_Note.Text = "In-app video playback is not available.";
        SetMediaPlayIcon(playing: true);
        Media_Video_Time_Text.Text = "0:00 / 0:00";
        mediaVideoTimeTimer.Stop();
        mediaVideoTimeSampleValid = false;
        mediaVideoTimeSamplePlaying = false;
        mediaVideoTimeSampleLength = -1;
        mediaVideoDisplayValid = false;
        mediaVideoDisplayLength = -1;
        videoSeekTimer.Stop();
        videoSeekPending = false;
        updatingVideoSeek = true;
        try {
            Media_Video_Seek_Slider.Maximum = 1;
            Media_Video_Seek_Slider.Value = 0;
        } finally {
            updatingVideoSeek = false;
        }
        int volume = MediaVideoConfiguredVolume();
        if (volume > 0) mediaVideoLastVolume = volume;
        updatingVideoVolume = true;
        try {
            Media_Video_Volume_Slider.Value = volume;
        } finally {
            updatingVideoVolume = false;
        }
        UpdateMediaVolumeUi(volume);
        UpdateMediaRepeatUi();
    }


    private void ShowMediaVideoFallback (string note) {
        StopMediaVideo();
        Media_Copy_MenuItem.IsEnabled = false;
        Media_Video_Host.Child = null;
        Media_Video_Host.Width = double.NaN;
        Media_Video_Host.Height = double.NaN;
        Media_Video_Host.IsVisible = false;
        Media_Video_Controls.IsVisible = false;
        Media_Video_Fallback.IsVisible = true;
        Media_Video_Note.Text = string.IsNullOrWhiteSpace(note)
            ? "In-app video playback is not available."
            : note;
        Media_Video_Panel.IsVisible = true;
        UpdateMediaPanelSize();
    }


    private void StopMediaVideo () {
        mediaVideoAwaitingFirstFrame = false;
        mediaVideoStartTimer.Stop();
        pendingMediaVideoPath = null;
        VideoPlayerSession? session = mediaVideoSession;
        mediaVideoSession = null;
        mediaVideoTimeTimer.Stop();
        long displayedTime = mediaVideoDisplayValid ? mediaVideoDisplayMs : -1;
        mediaVideoTimeSampleValid = false;
        mediaVideoTimeSamplePlaying = false;
        mediaVideoTimeSampleLength = -1;
        mediaVideoDisplayValid = false;
        mediaVideoDisplayLength = -1;
        videoSeekTimer.Stop();
        videoSeekPending = false;
        pendingVideoResumeMs = 0;
        if (session is not null) {
            string? path = mediaVideoPath;
            if (!string.IsNullOrEmpty(path)) {
                try {
                    long length = session.Length;
                    /// Prefer the exact position already shown on the slider
                    /// (the paused/display time) over a stale LibVLC sample.
                    long time = displayedTime >= 0 ? displayedTime : session.Time;
                    string key = MediaVideoKey(path);
                    if (length <= 0 && mediaVideoMemory.TryGetValue(key, out long existing)) {
                        /// Player never started (or failed to open): keep the
                        /// previously remembered position.
                        time = existing;
                    } else if (length > 0 && time >= length - 1000) {
                        time = 0;
                    }
                    mediaVideoMemory[key] = Math.Max(0, time);
                    RememberMediaVideoVolume(Math.Clamp(session.Volume, 0, 100));
                } catch { }
            }
            try { session.Dispose(); } catch { }
        }
        SaveMediaVideoVolume();
        Media_Video_Host.Child = null;
        videoSeekDragging = false;
        Media_Video_Time_Text.Text = "0:00 / 0:00";
        updatingVideoSeek = true;
        try {
            Media_Video_Seek_Slider.Value = 0;
        } finally {
            updatingVideoSeek = false;
        }
    }


    private void MediaBackdrop_OnPressed (object? sender, PointerPressedEventArgs e) {
        CloseMediaViewer();
    }

    private void MediaPanel_OnPressed (object? sender, PointerPressedEventArgs e) {
        e.Handled = true;
    }

    private async void MediaCopy_OnClicked (object? sender, RoutedEventArgs e) {
        if (Clipboard is null) return;
        if (mediaVideoPath is not null) {
            Bitmap? frame = mediaVideoSession?.CopyCurrentFrame();
            if (frame is null) return;
            try {
                await Clipboard.SetBitmapAsync(frame);
            } catch (Exception ex) {
                NetClient.instance.LogWarning($"Could not copy video frame: {ex.Message}");
            }
            return;
        }

        Bitmap? bitmap = mediaViewerBitmap ?? Media_Image.Source as Bitmap;
        if (bitmap is null) return;
        try {
            await Clipboard.SetBitmapAsync(bitmap);
        } catch (Exception ex) {
            NetClient.instance.LogWarning($"Could not copy image: {ex.Message}");
        }
    }

    private async void MediaOpenExternal_OnClicked (object? sender, RoutedEventArgs e) {
        string? path = mediaViewerPath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        try {
            if (TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
                await launcher.LaunchFileInfoAsync(new FileInfo(path));
        } catch (Exception ex) {
            NetClient.instance.LogWarning($"Could not open file: {ex.Message}");
        }
    }

    private async void MediaOpenFolder_OnClicked (object? sender, RoutedEventArgs e) {
        string? path = mediaViewerPath;
        if (string.IsNullOrEmpty(path)) return;
        string? folder = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        try {
            if (TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
                await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder));
        } catch (Exception ex) {
            NetClient.instance.LogWarning($"Could not open folder: {ex.Message}");
        }
    }


    // ---------------------------------------------------------------- window drag

    private void Window_PointerPressed (object? sender, PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        /// While logging in the full-window loading overlay covers the
        /// header, so allow dragging from anywhere on it.
        if (!Loading_Overlay.IsVisible) {
            Point position = e.GetPosition(this);
            double headerBottom = dragAreaHeight;
            if (Room_Header.TranslatePoint(new Point(0, Room_Header.Bounds.Height), this) is { } bottom)
                headerBottom = Math.Max(headerBottom, bottom.Y);
            if (position.Y > headerBottom) return;
        }

        if (IsInteractiveSource(e.Source)) return;

        if (e.ClickCount == 2) {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
            e.Handled = true;
            return;
        }

        BeginMoveDrag(e);
        e.Handled = true;
    }


    private void Window_PointerPressed_Unfocus (object? sender, PointerPressedEventArgs e) {
        if (e.Source is Visual visual &&
            (visual is TextBox || visual.FindAncestorOfType<TextBox>() is not null))
            return;

        if (FocusManager?.GetFocusedElement() is TextBox)
            FocusManager.ClearFocus();
    }


    private static bool IsInteractiveSource (object? source) {
        if (source is not Visual visual) return false;

        for (Visual? current = visual; current is not null; current = current.GetVisualParent()) {
            if (current is Button || current is TextBox || current is ToggleButton || current is CheckBox ||
                current is ListBox || current is ListBoxItem || current is ScrollBar || current is Slider ||
                current is TabItem || current is MenuItem)
                return true;

            if (current is Control control && (control.Name == "Tabs_Overlay" || control.Name == "UsersOverlay" ||
                control.Name == "Media_Overlay"))
                return true;
        }
        return false;
    }


    // ---------------------------------------------------------------- messages context copy

    private void Messages_ListView_PointerPressed (object? sender, PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(Messages_ListView).Properties.IsRightButtonPressed) return;

        contextMessage = null;
        contextSelectedText = string.Empty;
        UpdateMessageContextMenu();

        if (e.Source is not Visual visual) return;

        SelectableTextBlock? block = visual as SelectableTextBlock ??
            visual.FindAncestorOfType<SelectableTextBlock>();
        if (block is not null) {
            if (block.DataContext is Chat_Message message) contextMessage = message;
            try { contextSelectedText = block.SelectedText ?? string.Empty; } catch { }
        }

        if (contextMessage is null) {
            ListBoxItem? item = visual as ListBoxItem ?? visual.FindAncestorOfType<ListBoxItem>();
            if (item?.DataContext is Chat_Message itemMessage) contextMessage = itemMessage;
        }

        UpdateMessageContextMenu();
    }


    private void UpdateMessageContextMenu () {
        Guid selfGuid = NetClient.instance.SelfInfo?.guid ?? Guid.Empty;
        bool canEdit = selfGuid != Guid.Empty && contextMessage is Packet_Chat_Server chatMessage &&
            chatMessage.userGuid == selfGuid;
        bool canDelete = selfGuid != Guid.Empty && contextMessage switch {
            Packet_Chat_Server ownChat => ownChat.userGuid == selfGuid,
            Packet_File_Server ownFile => ownFile.userGuid == selfGuid,
            _ => false,
        };
        bool canCopy = !string.IsNullOrEmpty(MessagePlainText(contextMessage));
        Copy_Message_MenuItem.IsVisible = canCopy;
        Copy_Message_MenuItem.IsEnabled = canCopy;
        Edit_Message_MenuItem.IsVisible = canEdit;
        Edit_Message_MenuItem.IsEnabled = canEdit;
        Delete_Message_MenuItem.IsVisible = canDelete;
        Delete_Message_MenuItem.IsEnabled = canDelete;
    }


    private void DeleteMessage_OnClicked (object? sender, RoutedEventArgs e) {
        Guid selfGuid = NetClient.instance.SelfInfo?.guid ?? Guid.Empty;
        if (selfGuid == Guid.Empty) return;
        Guid roomGuid;
        Guid authorGuid;
        if (contextMessage is Packet_Chat_Server chat) {
            roomGuid = chat.roomGuid;
            authorGuid = chat.userGuid;
        } else if (contextMessage is Packet_File_Server file) {
            roomGuid = file.roomGuid;
            authorGuid = file.userGuid;
        } else return;
        if (authorGuid != selfGuid || contextMessage.guid == Guid.Empty) return;
        if (roomGuid == Guid.Empty && selectedRoom is not null) roomGuid = selectedRoom.guid;
        ConfirmDeleteMessage(roomGuid, contextMessage.guid);
    }


    /// Shared by the message list context menu and the file card context menu.
    public void ConfirmDeleteMessage (Guid roomGuid, Guid messageGuid) {
        if (messageGuid == Guid.Empty) return;
        OpenConfirmDialog("Delete message", "Delete this message for everyone?", "Delete",
            () => NetClient.instance.DeleteMessage(roomGuid, messageGuid),
            destructive: true, cancelSuccess: true);
    }


    private void EditMessage_OnClicked (object? sender, RoutedEventArgs e) {
        if (contextMessage is not Packet_Chat_Server chat) return;
        if (NetClient.instance.SelfInfo is not { } self || chat.userGuid != self.guid) return;
        if (selectedRoom is null) return;

        Room room = selectedRoom;
        Guid messageGuid = chat.guid;
        OpenInputDialog("Edit message", chat.Message, multiline: true, confirmText: "Save", text => {
            if (string.IsNullOrWhiteSpace(text)) return "Message cannot be empty";
            if (Encoding.UTF8.GetByteCount(text) > NetConfig.maxMessageLength)
                return "Message is too long";
            if (text == chat.Message) return null;
            NetClient.instance.EditMessage(room.guid, messageGuid, text);
            return null;
        });
    }


    private async void CopySelected_OnClicked (object? sender, RoutedEventArgs e) {
        string text = contextSelectedText;
        if (string.IsNullOrEmpty(text)) text = MessagePlainText(contextMessage);
        await SetClipboard(text);
    }


    private async void CopyMessage_OnClicked (object? sender, RoutedEventArgs e) {
        await SetClipboard(MessagePlainText(contextMessage));
    }


    private static string MessagePlainText (Chat_Message? message) {
        /// Attachments have no message text: copying a message must not put
        /// the attachment filename on the clipboard.
        return message switch {
            Packet_Chat_Server chat => chat.Message,
            Packet_ServerMessage_Runtime system => system.Message,
            _ => string.Empty,
        };
    }


    private async Task SetClipboard (string text) {
        if (string.IsNullOrEmpty(text)) return;
        if (Clipboard is not null) await Clipboard.SetTextAsync(text);
    }


    // ---------------------------------------------------------------- drag selection outside text

    private void Messages_Select_PointerPressed (object? sender, PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(Messages_ListView).Properties.IsLeftButtonPressed) return;
        if (e.Source is not Visual visual) return;

        /// Profile links (avatar / sender name) handle their own click.
        for (Visual? current = visual; current is not null; current = current.GetVisualParent()) {
            if (current is Control { Tag: string tag } && tag == MessagesStyles.ProfileTargetTag)
                return;
        }

        /// A direct click inside the text keeps the built-in behavior
        /// (caret placement, double-click word selection, keyboard selection).
        SelectableTextBlock? clickedBlock = visual as SelectableTextBlock ??
            visual.FindAncestorOfType<SelectableTextBlock>();
        if (clickedBlock is not null) {
            if (activeSelectBlock is not null && !ReferenceEquals(activeSelectBlock, clickedBlock)) {
                try { activeSelectBlock.ClearSelection(); } catch { }
            }
            activeSelectBlock = clickedBlock;
            return;
        }

        /// Do not steal presses from buttons, images or scrollbars.
        if (visual is Button || visual.FindAncestorOfType<Button>() is not null ||
            visual is Image || visual.FindAncestorOfType<Image>() is not null ||
            visual is ScrollBar || visual.FindAncestorOfType<ScrollBar>() is not null ||
            visual is TextBox || visual.FindAncestorOfType<TextBox>() is not null)
            return;

        ListBoxItem? item = visual as ListBoxItem ?? visual.FindAncestorOfType<ListBoxItem>();
        if (item is null) return;

        SelectableTextBlock? block = item.GetVisualDescendants().OfType<SelectableTextBlock>().FirstOrDefault();
        if (block is null) return;

        string text = block.Text ?? string.Empty;
        if (text.Length == 0) return;

        if (activeSelectBlock is not null && !ReferenceEquals(activeSelectBlock, block)) {
            try { activeSelectBlock.ClearSelection(); } catch { }
        }
        activeSelectBlock = block;
        dragSelectBlock = block;

        int index = GetTextIndexAt(block, e.GetPosition(block));
        dragSelectAnchor = index;
        SetBlockSelection(block, index, index);

        e.Pointer.Capture(Messages_ListView);
        e.Handled = true;
    }


    private void Messages_Select_PointerMoved (object? sender, PointerEventArgs e) {
        if (dragSelectBlock is null) return;
        if (!e.GetCurrentPoint(Messages_ListView).Properties.IsLeftButtonPressed) return;

        int index = GetTextIndexAt(dragSelectBlock, e.GetPosition(dragSelectBlock));
        int start = Math.Min(dragSelectAnchor, index);
        int end = Math.Max(dragSelectAnchor, index);
        SetBlockSelection(dragSelectBlock, start, end);
        e.Handled = true;
    }


    private void Messages_Select_PointerReleased (object? sender, PointerReleasedEventArgs e) {
        if (dragSelectBlock is null) return;
        dragSelectBlock = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }


    private void Messages_Select_PointerCaptureLost (object? sender, PointerCaptureLostEventArgs e) {
        dragSelectBlock = null;
    }


    private static void SetBlockSelection (SelectableTextBlock block, int start, int end) {
        try {
            block.SelectionStart = start;
            block.SelectionEnd = end;
        } catch {
            /// Selection API may reject transient out-of-range values.
        }
    }


    /// Character index nearest to the pointer, clamped to the layout so a
    /// drag outside the text selects to the nearest line edge.
    private static int GetTextIndexAt (SelectableTextBlock block, Point pointInBlock) {
        string text = block.Text ?? string.Empty;
        if (text.Length == 0) return 0;

        var layout = block.TextLayout;
        if (layout is null) return 0;

        Thickness padding = block.Padding;
        Point local = new Point(pointInBlock.X - padding.Left, pointInBlock.Y - padding.Top);

        double maxX = Math.Max(0, layout.Width);
        double maxY = Math.Max(0, layout.Height - 0.01);
        local = new Point(
            Math.Clamp(local.X, 0, maxX),
            Math.Clamp(local.Y, 0, maxY));

        var hit = layout.HitTestPoint(in local);
        return Math.Clamp(hit.TextPosition, 0, text.Length);
    }


    // ---------------------------------------------------------------- input / confirm dialog

    private void OpenInputDialog (string title, string initialText, bool multiline, string confirmText,
        Func<string, string?> submit) {
        dialogAction = null;
        dialogSubmit = submit;
        SetButtonTone(Dialog_Confirm_Button, success: true);
        SetButtonTone(Dialog_Cancel_Button, success: false);
        Dialog_Title.Text = title;
        Dialog_Message.IsVisible = false;
        Dialog_Input.IsVisible = true;
        Dialog_Input.Text = initialText ?? string.Empty;
        Dialog_Input.AcceptsReturn = multiline;
        Dialog_Input.TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap;
        Dialog_Input.Height = multiline ? 120 : 36;
        Dialog_Input.VerticalContentAlignment = multiline
            ? Avalonia.Layout.VerticalAlignment.Top
            : Avalonia.Layout.VerticalAlignment.Center;
        Dialog_Error.Text = string.Empty;
        Dialog_Confirm_Button.Content = confirmText;
        Dialog_Confirm_Button.IsEnabled = true;
        OpenOverlay(Dialog_Overlay, Dialog_Panel);

        Dispatcher.UIThread.Post(() => {
            if (!Dialog_Overlay.IsVisible || !Dialog_Input.IsVisible) return;
            Dialog_Input.Focus();
            Dialog_Input.SelectAll();
        }, DispatcherPriority.Render);
    }


    private static void SetButtonTone (Button button, bool success) {
        button.Classes.Remove("success");
        button.Classes.Remove("danger");
        button.Classes.Add(success ? "success" : "danger");
    }


    private void OpenConfirmDialog (string title, string message, string confirmText, Action confirm,
        bool destructive = false, bool cancelSuccess = false) {
        dialogSubmit = null;
        dialogAction = confirm;
        SetButtonTone(Dialog_Confirm_Button, success: !destructive);
        SetButtonTone(Dialog_Cancel_Button, success: cancelSuccess);
        Dialog_Title.Text = title;
        Dialog_Message.IsVisible = true;
        Dialog_Message.Text = message;
        Dialog_Input.IsVisible = false;
        Dialog_Error.Text = string.Empty;
        Dialog_Confirm_Button.Content = confirmText;
        Dialog_Confirm_Button.IsEnabled = true;
        OpenOverlay(Dialog_Overlay, Dialog_Panel);
    }


    private void CloseDialog () {
        dialogSubmit = null;
        dialogAction = null;
        CloseOverlay(Dialog_Overlay);
    }


    private void DialogBackdrop_OnPressed (object? sender, PointerPressedEventArgs e) {
        CloseDialog();
    }


    private void DialogPanel_OnPressed (object? sender, PointerPressedEventArgs e) {
        e.Handled = true;
    }


    private void DialogCancel_OnClicked (object? sender, RoutedEventArgs e) {
        CloseDialog();
    }


    private void DialogConfirm_OnClicked (object? sender, RoutedEventArgs e) {
        if (dialogSubmit is not null) {
            string? error = dialogSubmit(Dialog_Input.Text ?? string.Empty);
            if (error is not null) {
                Dialog_Error.Text = error;
                return;
            }
            CloseDialog();
            return;
        }

        if (dialogAction is not null) {
            Action action = dialogAction;
            CloseDialog();
            action();
        }
    }


    private void Dialog_Input_KeyDown (object? sender, KeyEventArgs e) {
        if (e.Key == Key.Escape) {
            CloseDialog();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Enter && dialogSubmit is not null) {
            bool confirm = !Dialog_Input.AcceptsReturn ||
                e.KeyModifiers.HasFlag(KeyModifiers.Control);
            if (confirm) {
                e.Handled = true;
                DialogConfirm_OnClicked(sender, new RoutedEventArgs());
            }
        }
    }


    // ---------------------------------------------------------------- room context menu

    private void Rooms_ListView_PointerPressed (object? sender, PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(Rooms_ListView).Properties.IsRightButtonPressed) return;

        ListBoxItem? item = e.Source as ListBoxItem;
        if (item is null && e.Source is Visual visual)
            item = visual.FindAncestorOfType<ListBoxItem>();

        contextRoom = item?.DataContext as Room;
        if (contextRoom is not null) UpdateRoomContextMenu(contextRoom);
    }


    private void Rooms_ListView_ContextRequested (object? sender, ContextRequestedEventArgs e) {
        Room? room = contextRoom ?? Rooms_ListView.SelectedItem as Room;
        if (room is null) return;
        contextRoom = room;
        UpdateRoomContextMenu(room);
    }


    private void UpdateRoomContextMenu (Room room) {
        Room_Rename_MenuItem.IsEnabled = true;
        Room_Pin_MenuItem.IsEnabled = true;
        Room_Pin_MenuItem.Header = room.pinned ? "Unpin" : "Pin";
        Room_Delete_MenuItem.IsEnabled = room.guid != Room.message_roomDefaultGuid;
    }


    private Room? RoomFromContext () {
        Room? room = contextRoom;
        if (room is null || !NetClient.instance.Rooms.Contains(room))
            room = Rooms_ListView.SelectedItem as Room;
        return room;
    }


    private void RoomRename_OnClicked (object? sender, RoutedEventArgs e) {
        Room? room = RoomFromContext();
        if (room is null) return;

        OpenInputDialog("Rename chat", room.name ?? string.Empty, multiline: false, confirmText: "Rename", text => {
            string name = text.Trim();
            if (name.Length == 0) return "Name cannot be empty";
            if (name.Length > NetConfig.maxRoomNameLength)
                return $"Name too long (max {NetConfig.maxRoomNameLength})";
            if (name == room.name) return null;

            /// Optimistic local update; the host rebroadcasts the authoritative name.
            room.name = name;
            NetClient.instance.RoomNames[room.guid] = name;
            room.SaveMeta();
            NetClient.instance.RenameRoom(room.guid, name);
            RefreshRoomsList();
            UpdateSelectedRoomHeader();
            return null;
        });
    }


    private void RoomPin_OnClicked (object? sender, RoutedEventArgs e) {
        Room? room = RoomFromContext();
        if (room is null) return;

        bool pinned = !room.pinned;
        room.pinned = pinned;
        room.SaveMeta();
        NetClient.instance.SetRoomPinned(room.guid, pinned);
        RefreshRoomsList();
        UpdateSelectedRoomHeader();
        UpdateRoomContextMenu(room);
    }


    private void RoomDelete_OnClicked (object? sender, RoutedEventArgs e) {
        Room? room = RoomFromContext();
        if (room is null) return;
        if (room.guid == Room.message_roomDefaultGuid) return;

        string name = room.name ?? string.Empty;
        Guid roomGuid = room.guid;
        OpenConfirmDialog("Delete chat", $"Delete \"{name}\" for everyone?", "Delete", () => {
            NetClient.instance.DeleteRoom(roomGuid);
        }, destructive: true);
    }


    private void Room_Updated (Room room) {
        RunOnUI(() => {
            RefreshRoomsList();
            UpdateSelectedRoomHeader();
        });
    }


    private void Room_Deleted (Guid roomGuid) {
        RunOnUI(() => {
            RefreshRoomsList();
            if (selectedRoom is null || !NetClient.instance.Rooms.Contains(selectedRoom))
                RoomSelect(displayedRooms.FirstOrDefault());
        });
    }


    private void RefreshRoomsList () {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(RefreshRoomsList);
            return;
        }

        selectingRoom = true;
        try {
            displayedRooms.Clear();
            foreach (Room room in NetClient.instance.Rooms.OrderByDescending(r => r.pinned))
                displayedRooms.Add(room);

            Room? selected = selectedRoom;
            Rooms_ListView.SelectedItem = selected is not null && displayedRooms.Contains(selected)
                ? selected
                : null;

            if (contextRoom is not null && !displayedRooms.Contains(contextRoom))
                contextRoom = null;
        } finally {
            selectingRoom = false;
        }
    }


    private void UpdateResizerLine () {
        bool show = resizerHovered || resizerDragging;
        Resizer_Line.IsVisible = show;
        Resizer_Line.Opacity = show ? 0.45 : 0;
    }

    private void Resizer_PointerEntered (object? sender, PointerEventArgs e) {
        resizerHovered = true;
        UpdateResizerLine();
    }

    private void Resizer_PointerExited (object? sender, PointerEventArgs e) {
        resizerHovered = false;
        UpdateResizerLine();
    }

    private void Resizer_PointerPressed (object? sender, PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(Resizer).Properties.IsLeftButtonPressed) return;
        resizerDragging = true;
        UpdateResizerLine();
    }

    private void Resizer_PointerReleased (object? sender, PointerReleasedEventArgs e) {
        resizerDragging = false;
        resizerHovered = Resizer.IsPointerOver;
        UpdateResizerLine();
    }

    private void Resizer_PointerCaptureLost (object? sender, PointerCaptureLostEventArgs e) {
        resizerDragging = false;
        resizerHovered = Resizer.IsPointerOver;
        UpdateResizerLine();
    }


    private void UpdateSelectedRoomHeader () {
        if (selectedRoom is null) {
            Room_Text.Text = "Room";
            Room_Icon_Host.Content = null;
            return;
        }
        Room_Text.Text = selectedRoom.name ?? selectedRoom.ToString();
        Room_Icon_Host.Content = RoomIcon.Create(selectedRoom, 28);
    }


    // ---------------------------------------------------------------- net event handlers

    private void Rooms_Changed (object? sender, NotifyCollectionChangedEventArgs e) {
        RunOnUI(() => {
            RefreshRoomsList();
            Room? pendingRoom = FindPendingDirectRoom();
            if (pendingRoom is not null) {
                pendingDirectChatGuid = Guid.Empty;
                RoomSelect(pendingRoom);
                return;
            }
            if (selectedRoom is not null && NetClient.instance.Rooms.Contains(selectedRoom)) {
                UpdateSelectedRoomHeader();
                return;
            }
            RoomSelect(displayedRooms.FirstOrDefault());
        });
    }


    private Room? FindPendingDirectRoom () {
        if (pendingDirectChatGuid == Guid.Empty) return null;
        Guid self = NetClient.instance.SelfInfo?.guid ?? Guid.Empty;
        foreach (Room room in NetClient.instance.Rooms) {
            if (room?.MemberGuids is null || room.MemberGuids.Count != 2) continue;
            if (!room.MemberGuids.Contains(pendingDirectChatGuid)) continue;
            if (self != Guid.Empty && !room.MemberGuids.Contains(self)) continue;
            return room;
        }
        return null;
    }


    private void Users_ListView_PointerPressed (object? sender, PointerPressedEventArgs e) {
        if (sender is not ListBox list) return;

        ListBoxItem? item = e.Source as ListBoxItem;
        if (item is null && e.Source is Visual visual)
            item = visual.FindAncestorOfType<ListBoxItem>();
        if (item is null) return;

        PointerPointProperties properties = e.GetCurrentPoint(list).Properties;
        if (properties.IsRightButtonPressed) {
            list.SelectedItem = item.DataContext;
            return;
        }
        if (properties.IsLeftButtonPressed && item.DataContext is ClientInfo info) {
            /// Open a profile in the Account tab (read-only for other users).
            Dispatcher.UIThread.Post(() => OpenUserAccount(info));
        }
    }


    private void Online_Changed (object? sender, NotifyCollectionChangedEventArgs e) {
        RunOnUI(RefreshOnlineUsers);
    }


    private void RefreshOnlineUsers () {
        displayedOnlineUsers.Clear();
        foreach (ClientInfo info in NetClient.instance.UsersOnline) {
            if (info is null) continue;
            displayedOnlineUsers.Add(info);
        }
    }


    /// Opens a user profile in the account overlay. Other overlays are closed
    /// first so closing the account always returns straight to the chat.
    public void OpenUserAccount (ClientInfo info) {
        if (info is null) return;
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => OpenUserAccount(info));
            return;
        }
        OpenAccountLayer(UserColors.IsSelf(info) ? null : info);
    }

    private void OpenAccountLayer (ClientInfo? target) {
        viewedAccount = target;
        ShowTab(settings: false);
    }

    private void CloseAccountLayer () {
        viewedAccount = null;
        CloseOverlay(Tabs_Overlay);
    }

    private void CloseTabsLayer () {
        viewedAccount = null;
        CloseOverlay(Tabs_Overlay);
    }


    private void Connection_Lost () {
        NetClient.instance.LogWarning(NetConfig.message_serverLost);
    }
    private void DisconnectClose () {
        Dispatcher.UIThread.Post(Close);
    }


    private void Connected_AutoLogin (string message) {
        if (!autoLoginPending || NetClient.instance.IsLoggedIn) return;
        if (!NetClient.instance.Config.autoLogin) return;
        if (string.IsNullOrEmpty(NetClient.instance.Config.login)) return;
        if (!NetConfig.isValidPassword(NetClient.instance.Config.password)) return;

        autoLoginPending = false;
        Dispatcher.UIThread.Post(() => {
            SetLoadingText("Logging in...");
            NetClient.instance.LoginRequest();
        });
    }


    private void Login_Accepted_Event () {
        autoLoginPending = false;
        RunOnUI(() => {
            HideLoadingOverlay();
            RefreshOnlineUsers();
        });
    }


    private void Sync_Logins_Changed (System.Collections.ObjectModel.ObservableCollection<ClientInfo> logins) {
        RunOnUI(() => {
            RefreshOnlineUsers();
            UpdateAccountButton();
            if (selectedRoom is not null) RefreshMessages(resetScroll: false);
            if (Account_Tab.IsVisible && Tabs_Overlay.IsVisible) {
                if (viewedAccount is not null) {
                    ClientInfo? updated = NetClient.instance.UsersAll
                        .FirstOrDefault(x => x is not null && x.guid == viewedAccount.guid);
                    if (updated is not null) {
                        viewedAccount = updated;
                        LoadAccountTab(updated);
                    } else {
                        ResetAccountPreview();
                    }
                } else {
                    ResetAccountPreview();
                }
            }
        });
    }


    private void File_Received (Packet_File_Server file) {
        RunOnUI(() => {
            if (selectedRoom is null || selectedRoom.guid != file.roomGuid) return;
            /// Refresh only the affected row: rebuilding the whole list resets
            /// the virtualizing panel and makes the scroller jump as an image
            /// replaces its download placeholder.
            int index = FindDisplayedIndex(file.guid);
            if (index < 0) return;
            RefreshDisplayedFileMessage(index, file);
        });
    }


    private void File_Transfer (Guid roomGuid, Guid fileGuid, FileTransferPhase phase,
        FileTransferStatus status, long done, long total) {
        Dispatcher.UIThread.Post(() => {
            FileTransfers.Update(fileGuid, phase, status, done, total);
            if (status == FileTransferStatus.Progress) return;
            /// Rows update their progress bar in place; only terminal states
            /// need a rebuilt row (download button or actual preview).
            RefreshDisplayedFileByGuid(roomGuid, fileGuid);
        });
    }


    private void RefreshDisplayedFileByGuid (Guid roomGuid, Guid fileGuid) {
        if (selectedRoom is null || selectedRoom.guid != roomGuid) return;
        int index = FindDisplayedIndex(fileGuid);
        if (index < 0) return;
        if (displayedMessages[index] is Packet_File_Server file)
            RefreshDisplayedFileMessage(index, file);
    }


    private void VideoThumbnailReady (string path) {
        Dispatcher.UIThread.Post(() => {
            if (selectedRoom is null || string.IsNullOrEmpty(path)) return;
            for (int i = displayedMessages.Count - 1; i >= 0; i--) {
                if (displayedMessages[i] is not Packet_File_Server file) continue;
                string name = Dirs.SanitizeFileName(file.name ?? string.Empty);
                if (string.IsNullOrWhiteSpace(name)) name = "file";
                string filePath = Dirs.chatFileResolvePath(file.roomGuid.ToString(), file.guid, file.storageGuid, name);
                if (!string.Equals(filePath, path, StringComparison.OrdinalIgnoreCase)) continue;
                RefreshDisplayedFileMessage(i, file);
            }
        });
    }


    /// Rebuild a single displayed message row in place (e.g. a file message
    /// whose image just became available) while keeping the viewport anchored
    /// to the same content.
    private void RefreshDisplayedFileMessage (int index, Packet_File_Server file) {
        if (messagesScrollViewer is null || selectedRoom is null) return;

        bool wasFollowing = IsFollowing() || IsNearBottom();
        double oldOffset = messagesScrollViewer.Offset.Y;
        double oldFollowed = followedOffset;
        Guid anchorGuid = Guid.Empty;
        double anchorTop = 0;
        bool hasAnchor = !wasFollowing && CaptureScrollAnchor(out anchorGuid, out anchorTop);

        /// A fresh instance forces the item template to rebuild the row.
        Packet_File_Server replacement = new Packet_File_Server {
            guid = file.guid,
            roomGuid = file.roomGuid,
            userGuid = file.userGuid,
            name = file.name,
            size = file.size,
            timestamp = file.timestamp,
            hash = file.hash,
            storageGuid = file.storageGuid,
        };

        programmaticScroll = true;
        try {
            displayedMessages[index] = replacement;
            Messages_ListView.UpdateLayout();
            double maxOffset = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
            double target = oldOffset;
            if (wasFollowing) {
                target = maxOffset;
            } else if (hasAnchor) {
                int anchorIndex = FindDisplayedIndex(anchorGuid);
                Control? container = anchorIndex >= 0 ? Messages_ListView.ContainerFromIndex(anchorIndex) : null;
                Point? top = container?.TranslatePoint(new Point(0, 0), messagesScrollViewer);
                if (top is not null) target = oldOffset + (top.Value.Y - anchorTop);
            }
            target = Math.Clamp(target, 0, maxOffset);
            messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, target);
            if (wasFollowing) {
                followedOffset = target;
                scrollAtEnd = IsAtEnd();
            } else {
                followedOffset = oldFollowed;
            }
        } finally {
            programmaticScroll = false;
        }
    }


    private void LoggedOut () {
        Dispatcher.UIThread.Post(() => {
            if (switchingToLogin) return;
            switchingToLogin = true;
            ShowLoginWindow(null, suppressAuto: true);
            NetClient.instance.Start(true);
        });
    }


    private void HandleLoginFailed (string message) {
        Dispatcher.UIThread.Post(() => {
            if (switchingToLogin) return;
            switchingToLogin = true;
            ShowLoginWindow(message, suppressAuto: true);
        });
    }


    private void ShowLoginWindow (string? status, bool suppressAuto) {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return;

        WindowLogin login = new WindowLogin {
            DataContext = new WindowLogin_ViewModel(),
            SuppressAutoLogin = suppressAuto,
            InitialStatus = status,
        };
        desktop.MainWindow = login;
        login.Show();

        foreach (Window window in desktop.Windows.Where(w => w is WindowChat).ToList())
            window.Close();
    }


    internal void SetStatus (string message) {
        /// Only typing notices belong on the status line; event notices such
        /// as file progress, copy confirmations or connection messages stay
        /// out of the chat UI (they are logged to the console instead).
        if (!IsTypingNotice(message)) return;

        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => Status_Text.Text = message);
            return;
        }

        Status_Text.Text = message;
    }

    private static bool IsTypingNotice (string? message) =>
        !string.IsNullOrEmpty(message) &&
        message.Contains("typing", StringComparison.OrdinalIgnoreCase);


    private void UpdateAccountButton () {
        ClientInfo? self = NetClient.instance.SelfInfo;
        string name = self?.name ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name)) name = NetClient.instance.Config.login;
        Account_Button_Text.Text = name;
        Bitmap? avatar = Avatar.TryBitmap(self?.avatar);
        if (avatar is not null) {
            Account_Button_Avatar.Background = new ImageBrush(avatar) {
                Stretch = Stretch.UniformToFill,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center,
            };
            Account_Button_Scrim.IsVisible = true;
        } else {
            Account_Button_Avatar.Background = null;
            Account_Button_Scrim.IsVisible = false;
        }
        Title = NetConfig.NameChat(name);
    }


    // ---------------------------------------------------------------- users overlay / room start

    private async void RoomStart (object? sender, RoutedEventArgs e) {
        ClientInfo? infoOnline = UsersOnline_ListView.SelectedItem as ClientInfo;
        ClientInfo? infoAll = UsersAll_ListView.SelectedItem as ClientInfo;
        if (infoOnline is null && infoAll is null) return;

        Guid userGuid;
        if (infoOnline is not null) {
            userGuid = infoOnline.guid;
        } else {
            userGuid = infoAll!.guid;
        }

        /// Select the direct room as soon as the server echoes Room_Create.
        pendingDirectChatGuid = userGuid;
        try {
            await NetClient.instance.SendMessage_Shared(
                NetClient.instance.tcpClient, PacketTypes.Room_Create, userGuid.ToString().ToPayload());
        } catch {
            if (pendingDirectChatGuid == userGuid) pendingDirectChatGuid = Guid.Empty;
        }

        UsersHide();
    }

    public void Rooms_ListView_SelectionChanged (object? sender, SelectionChangedEventArgs e) {
        if (selectingRoom) return;
        if (sender is not ListBox list) return;
        if (list.SelectedItem is not Room room) return;

        pendingDirectChatGuid = Guid.Empty;
        RoomSelect(room);
    }


    public void Users_OnClicked (object? sender, RoutedEventArgs e) {
        UsersToggle();
    }
    public void UsersOverlay_OnClicked (object? sender, PointerPressedEventArgs e) {
        e.Handled = true;
    }

    private void UsersToggle () {
        if (MediaOverlayAbovePanels) CloseMediaViewer();
        if (Dialog_Overlay.IsVisible) CloseDialog();
        if (UsersOverlay.IsVisible) {
            CloseOverlay(UsersOverlay);
        } else {
            if (Tabs_Overlay.IsVisible) {
                viewedAccount = null;
                CloseOverlay(Tabs_Overlay);
            }
            OpenOverlay(UsersOverlay, Users_Panel);
        }
    }

    private void UsersHide (object? sender, PointerPressedEventArgs e) {
        CloseOverlay(UsersOverlay);
    }
    private void UsersHide () {
        CloseOverlay(UsersOverlay);
    }


    // ---------------------------------------------------------------- settings / account tabs

    private void Settings_OnClicked (object? sender, RoutedEventArgs e) {
        if (MediaOverlayAbovePanels) CloseMediaViewer();
        if (Dialog_Overlay.IsVisible) CloseDialog();
        if (Tabs_Overlay.IsVisible && Settings_Tab.IsVisible) {
            CloseTabsLayer();
            return;
        }
        ShowTab(settings: true);
    }

    private void Account_OnClicked (object? sender, RoutedEventArgs e) {
        if (MediaOverlayAbovePanels) CloseMediaViewer();
        if (Dialog_Overlay.IsVisible) CloseDialog();
        if (Tabs_Overlay.IsVisible && Account_Tab.IsVisible && viewedAccount is null) {
            CloseAccountLayer();
            return;
        }
        OpenAccountLayer(null);
    }

    private void ShowTab (bool settings) {
        CloseOverlay(UsersOverlay);
        bool wasOpen = Tabs_Overlay.IsVisible;

        if (settings) viewedAccount = null;
        StackPanel incomingTab = settings ? Settings_Tab : Account_Tab;
        StackPanel outgoingTab = settings ? Account_Tab : Settings_Tab;
        outgoingTab.Classes.Remove("shown");
        incomingTab.Classes.Remove("shown");
        Settings_Tab.IsVisible = settings;
        Account_Tab.IsVisible = !settings;
        Settings_Footer.IsVisible = settings;
        Tab_Title.Text = settings ? "Settings" : "Account";

        if (!wasOpen) OpenOverlay(Tabs_Overlay, Tabs_Panel);
        AnimateTabIn(incomingTab);

        if (settings) SyncStyleBoxesFromInstance();
        else LoadAccountTab(viewedAccount);
    }

    private void Tabs_Backdrop_OnPressed (object? sender, PointerPressedEventArgs e) {
        CloseTabsLayer();
    }

    private void Tabs_Panel_OnPressed (object? sender, PointerPressedEventArgs e) {
        e.Handled = true;
    }


    // ---------------------------------------------------------------- settings tab

    private sealed record StyleField (string Key, string Label, Func<VoidStyle, string> Get, Action<VoidStyle, string> Set);

    static readonly StyleField[] styleFields = {
        new("Foreground", "Foreground", s => s.Foreground, (s, v) => s.Foreground = v),
        new("Background", "Background", s => s.Background, (s, v) => s.Background = v),
        new("BackgroundInner", "Inner background", s => s.BackgroundInner, (s, v) => s.BackgroundInner = v),
        new("Accent", "Accent", s => s.Accent, (s, v) => s.Accent = v),
        new("AccentAlt", "Accent alt", s => s.AccentAlt, (s, v) => s.AccentAlt = v),
        new("Hover", "Hover", s => s.Hover, (s, v) => s.Hover = v),
        new("Select", "Select", s => s.Select, (s, v) => s.Select = v),
        new("Support", "Support / grey", s => s.Support, (s, v) => s.Support = v),
        new("MessageText", "Message text", s => s.MessageText, (s, v) => s.MessageText = v),
    };

    private readonly Dictionary<string, TextBox> styleBoxes = new();
    private readonly Dictionary<string, Button> styleSwatches = new();
    private readonly Dictionary<string, ColorView> stylePalettes = new();
    private Slider? styleFontScaleSlider;
    private TextBlock? styleFontScaleValue;
    private bool loadingStyleBoxes;
    private bool updatingStylePalette;

    private const string settingsRowColumns = "*,180,Auto";

    private void AddSettingsGroup (string title, double top) {
        Settings_Fields_Panel.Children.Add(new TextBlock {
            Text = title,
            Classes = { "settingsGroup" },
            Margin = new Thickness(4, top, 0, 2),
        });
    }

    private void BuildSettingsPanel () {
        AddSettingsGroup("Attachments", 0);

        CheckBox showOriginalSize = new CheckBox {
            Content = "Show images at original size",
            IsChecked = NetClient.instance.Config.showImagesOriginalSize,
            Margin = new Thickness(0, 0, 0, 6),
        };
        SetAutomation(showOriginalSize, "ShowImagesOriginalSize");
        ToolTip.SetTip(showOriginalSize, "Small images are shown as they are instead of being enlarged");
        showOriginalSize.IsCheckedChanged += (_, _) => {
            if (NetClient.instance.Config is null) return;
            bool value = showOriginalSize.IsChecked == true;
            if (NetClient.instance.Config.showImagesOriginalSize == value) return;
            NetClient.instance.Config.showImagesOriginalSize = value;
            NetClient.instance.Config.Save();
            Style_Status_Text.Text = "Settings saved";
            if (selectedRoom is not null) RefreshMessages(resetScroll: false);
        };
        Settings_Fields_Panel.Children.Add(showOriginalSize);

        CheckBox autoDownloadShareMedia = new CheckBox {
            Content = "Auto-download shared media",
            IsChecked = NetClient.instance.Config.autoDownloadShareMedia,
            Margin = new Thickness(0, 0, 0, 6),
        };
        SetAutomation(autoDownloadShareMedia, "AutoDownloadShareMedia");
        ToolTip.SetTip(autoDownloadShareMedia, "Shared images, videos and audio download automatically, regardless of the size limit");
        autoDownloadShareMedia.IsCheckedChanged += (_, _) => {
            if (NetClient.instance.Config is null) return;
            bool value = autoDownloadShareMedia.IsChecked == true;
            if (NetClient.instance.Config.autoDownloadShareMedia == value) return;
            NetClient.instance.Config.autoDownloadShareMedia = value;
            NetClient.instance.Config.Save();
            Style_Status_Text.Text = "Settings saved";
            NetClient.instance.AutoDownloadPendingFiles();
        };
        Settings_Fields_Panel.Children.Add(autoDownloadShareMedia);

        Grid autoDownloadRow = new Grid {
            ColumnDefinitions = new ColumnDefinitions(settingsRowColumns),
            ColumnSpacing = 8,
            Margin = new Thickness(0, 0, 0, 6),
        };
        TextBlock autoDownloadLabel = new TextBlock {
            Text = "Auto-download limit",
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Foreground = new SolidColorBrush(VoidStyle.ParseColor(VoidStyle.instance.Support, Colors.Gray)),
        };
        Grid.SetColumn(autoDownloadLabel, 0);
        autoDownloadRow.Children.Add(autoDownloadLabel);

        long defaultLimitMb = Math.Max(0, NetClient.instance.Config.autoDownloadMaxFileSizeLimit / (1024L * 1024L));
        TextBox autoDownloadBox = new TextBox {
            Text = defaultLimitMb.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Height = 30,
            Padding = new Thickness(8, 4, 0, 0),
        };
        SetAutomation(autoDownloadBox, "Config_AutoDownloadLimit_Box");
        ToolTip.SetTip(autoDownloadBox, "Files up to this size download automatically. Larger files wait for a manual download.");
        Grid.SetColumn(autoDownloadBox, 1);
        autoDownloadRow.Children.Add(autoDownloadBox);

        TextBlock autoDownloadUnit = new TextBlock {
            Text = "MB",
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Foreground = new SolidColorBrush(VoidStyle.ParseColor(VoidStyle.instance.Support, Colors.Gray)),
        };
        Grid.SetColumn(autoDownloadUnit, 2);
        autoDownloadRow.Children.Add(autoDownloadUnit);

        autoDownloadBox.TextChanged += (_, _) => {
            if (NetClient.instance.Config is null) return;
            string text = autoDownloadBox.Text?.Trim() ?? string.Empty;
            if (!double.TryParse(text, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double mb) ||
                double.IsNaN(mb) || double.IsInfinity(mb) || mb < 0) {
                Style_Status_Text.Text = $"Invalid auto-download limit: {text}";
                return;
            }
            long maxMb = NetConfig.maxFileSize / (1024L * 1024L);
            if (mb > maxMb) {
                Style_Status_Text.Text = $"Auto-download limit must be at most {maxMb} MB";
                return;
            }
            long bytes = (long)Math.Round(mb * 1024d * 1024d);
            if (NetClient.instance.Config.autoDownloadMaxFileSizeLimit == bytes) return;
            NetClient.instance.Config.autoDownloadMaxFileSizeLimit = bytes;
            NetClient.instance.Config.Save();
            Style_Status_Text.Text = "Settings saved";
            NetClient.instance.AutoDownloadPendingFiles();
        };
        Settings_Fields_Panel.Children.Add(autoDownloadRow);

        AddSettingsGroup("Style", 10);

        Grid scaleRow = new Grid {
            ColumnDefinitions = new ColumnDefinitions(settingsRowColumns),
            ColumnSpacing = 8,
        };
        TextBlock scaleLabel = new TextBlock {
            Text = "Font size scale",
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Foreground = new SolidColorBrush(VoidStyle.ParseColor(VoidStyle.instance.Support, Colors.Gray)),
        };
        Grid.SetColumn(scaleLabel, 0);
        scaleRow.Children.Add(scaleLabel);

        Slider scaleSlider = new Slider {
            Minimum = VoidStyle.FontScaleMin,
            Maximum = VoidStyle.FontScaleMax,
            TickFrequency = VoidStyle.FontScaleStep,
            IsSnapToTickEnabled = true,
            Value = Math.Clamp(VoidStyle.instance.FontScale, VoidStyle.FontScaleMin, VoidStyle.FontScaleMax),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            /// Fluent's horizontal slider template is 50px tall with the track
            /// centred inside; negative margins keep the row compact while
            /// centring the track against the label and value.
            Margin = new Thickness(0, -11, 0, -11),
        };
        SetAutomation(scaleSlider, "Style_FontScale_Slider");
        ToolTip.SetTip(scaleSlider, "Scales all interface and message text");
        Grid.SetColumn(scaleSlider, 1);
        scaleRow.Children.Add(scaleSlider);

        TextBlock scaleValue = new TextBlock {
            Text = FormatFontScale(scaleSlider.Value),
            Width = 60,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };
        Grid.SetColumn(scaleValue, 2);
        scaleRow.Children.Add(scaleValue);

        scaleSlider.ValueChanged += (_, e) => {
            double value = Math.Clamp(Math.Round(e.NewValue / VoidStyle.FontScaleStep) * VoidStyle.FontScaleStep,
                VoidStyle.FontScaleMin, VoidStyle.FontScaleMax);
            scaleValue.Text = FormatFontScale(value);
            if (loadingStyleBoxes) return;
            if (Math.Abs(VoidStyle.instance.FontScale - value) < 0.0005) return;
            VoidStyle.instance.FontScale = value;
            App.RefreshStyle();
            SaveStyleAutomatically();
        };
        styleFontScaleSlider = scaleSlider;
        styleFontScaleValue = scaleValue;
        Settings_Fields_Panel.Children.Add(scaleRow);

        foreach (StyleField field in styleFields) {
            Grid row = new Grid {
                ColumnDefinitions = new ColumnDefinitions(settingsRowColumns),
                ColumnSpacing = 8,
            };

            TextBlock label = new TextBlock {
                Text = field.Label,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Foreground = new SolidColorBrush(VoidStyle.ParseColor(VoidStyle.instance.Support, Colors.Gray)),
            };
            Grid.SetColumn(label, 0);
            row.Children.Add(label);

            TextBox box = new TextBox {
                Text = field.Get(VoidStyle.instance),
                Height = 30,
                Padding = new Thickness(8, 4, 0, 0),
            };
            SetAutomation(box, "Style_" + field.Key + "_Box");
            Grid.SetColumn(box, 1);
            row.Children.Add(box);

            Color initialColor = VoidStyle.ParseColor(field.Get(VoidStyle.instance), Colors.Gray);
            ColorView palette = new ColorView {
                Color = initialColor,
                IsAlphaEnabled = true,
                IsAlphaVisible = true,
                IsColorPaletteVisible = true,
                IsColorSpectrumVisible = true,
                IsHexInputVisible = true,
                MinWidth = 300,
            };
            SetAutomation(palette, "Style_" + field.Key + "_Palette");
            Button swatch = new Button {
                Classes = { "swatchButton" },
                Background = new SolidColorBrush(initialColor),
                Flyout = new Flyout {
                    Content = palette,
                    Placement = PlacementMode.BottomEdgeAlignedRight,
                },
            };
            SetAutomation(swatch, "Style_" + field.Key + "_Swatch");
            Grid.SetColumn(swatch, 2);
            row.Children.Add(swatch);

            StyleField captured = field;
            box.TextChanged += (_, _) => {
                if (loadingStyleBoxes || updatingStylePalette) return;
                string text = box.Text?.Trim() ?? string.Empty;
                if (!VoidStyle.IsValidColor(text)) {
                    Style_Status_Text.Text = $"Invalid color: {text}";
                    return;
                }
                string current = captured.Get(VoidStyle.instance);
                if (string.Equals(current, text, StringComparison.Ordinal)) return;
                Color color = Color.Parse(text);
                /// Don't rewrite/save for a spelling variant of the same colour
                /// (e.g. typed "Red" when the stored value is already the same).
                if (VoidStyle.IsValidColor(current) &&
                    VoidStyle.ParseColor(current, Colors.Transparent) == color)
                    return;
                swatch.Background = new SolidColorBrush(color);
                if (palette.Color != color) {
                    updatingStylePalette = true;
                    try {
                        palette.Color = color;
                    } finally {
                        updatingStylePalette = false;
                    }
                }
                captured.Set(VoidStyle.instance, text);
                App.RefreshStyle();
                SaveStyleAutomatically();
            };
            palette.ColorChanged += (_, e) => {
                if (loadingStyleBoxes || updatingStylePalette) return;
                /// Color.ToString() returns named colors for exact matches (e.g. "White"),
                /// which would rewrite the stored text; emit canonical hex instead.
                Color c = e.NewColor;
                string hex = c.A == 255
                    ? $"#{c.R:X2}{c.G:X2}{c.B:X2}"
                    : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
                if (!string.Equals(box.Text?.Trim(), hex, StringComparison.OrdinalIgnoreCase))
                    box.Text = hex;
            };

            styleBoxes[field.Key] = box;
            styleSwatches[field.Key] = swatch;
            stylePalettes[field.Key] = palette;
            Settings_Fields_Panel.Children.Add(row);
        }
    }

    private static string FormatFontScale (double value) => $"{Math.Round(value * 100)}%";

    private static void SetAutomation (Control control, string id) {
        control.Name = id;
        AutomationProperties.SetAutomationId(control, id);
        AutomationProperties.SetName(control, id);
    }

    private void SyncStyleBoxesFromInstance () {
        loadingStyleBoxes = true;
        try {
            if (styleFontScaleSlider is not null) {
                double scale = Math.Clamp(VoidStyle.instance.FontScale, VoidStyle.FontScaleMin, VoidStyle.FontScaleMax);
                styleFontScaleSlider.Value = scale;
                if (styleFontScaleValue is not null) styleFontScaleValue.Text = FormatFontScale(scale);
            }
            foreach (StyleField field in styleFields) {
                string value = field.Get(VoidStyle.instance);
                Color color = VoidStyle.ParseColor(value, Colors.Gray);
                if (styleBoxes.TryGetValue(field.Key, out TextBox? box)) box.Text = value;
                if (styleSwatches.TryGetValue(field.Key, out Button? swatch))
                    swatch.Background = new SolidColorBrush(color);
                if (stylePalettes.TryGetValue(field.Key, out ColorView? palette))
                    palette.Color = color;
            }
        } finally {
            loadingStyleBoxes = false;
        }
    }

    private void SaveStyleAutomatically () {
        VoidStyle.instance.Save();
        Style_Status_Text.Text = "Saved automatically";
    }

    private void StyleReset_OnClicked (object? sender, RoutedEventArgs e) {
        VoidStyle.instance.FontScale = VoidStyle.Defaults.FontScale;
        foreach (StyleField field in styleFields)
            field.Set(VoidStyle.instance, field.Get(VoidStyle.Defaults));
        VoidStyle.instance.Save();
        SyncStyleBoxesFromInstance();
        App.RefreshStyle();
        Style_Status_Text.Text = "Defaults restored and saved";
    }

    private void OnStyleChanged () {
        RunOnUI(() => {
            if (selectedRoom is not null) RefreshMessages(resetScroll: false);
        });
    }


    // ---------------------------------------------------------------- account tab

    private void ResetAccountTab () {
        LoadAccountTab(viewedAccount);
    }

    private void LoadAccountTab (ClientInfo? target) {
        ClientInfo? self = NetClient.instance.SelfInfo;
        bool editable = target is null;
        ClientInfo? source = target ?? self;

        loadingAccount = true;
        try {
            pendingAvatar = source?.avatar ?? string.Empty;
            if (editable) {
                Account_Name_Box.Text = source?.name ?? NetClient.instance.Config.login;
                Account_ColorUser_Box.Text = UserColors.UserColor(self, UserColors.DefaultUserColor);
                Account_ColorChat_Box.Text = UserColors.MessageColor(self, UserColors.DefaultMessageColor);
            } else {
                Account_Name_Box.Text = source?.name ?? source?.login ?? string.Empty;
                Account_ColorUser_Box.Text = UserColors.UserColor(source, UserColors.DefaultUserColor);
                Account_ColorChat_Box.Text = UserColors.MessageColor(source, UserColors.DefaultMessageColor);
            }

            Account_Name_Box.IsReadOnly = !editable;
            Account_ColorUser_Box.IsReadOnly = !editable;
            Account_ColorChat_Box.IsReadOnly = !editable;
            Account_Avatar_Choose_Button.IsVisible = editable;
            Account_Avatar_Reset_Button.IsVisible = editable;
            Account_Buttons_Panel.IsVisible = editable;
            Account_Status_Text.IsVisible = editable;
            Account_Status_Text.Text = string.Empty;
        } finally {
            loadingAccount = false;
        }
        ResetAccountPreview();
    }

    private ClientInfo BuildAccountPreview () {
        string fallbackName = viewedAccount?.login ?? NetClient.instance.Config.login;
        return new ClientInfo {
            login = fallbackName,
            name = string.IsNullOrWhiteSpace(Account_Name_Box?.Text) ? fallbackName : Account_Name_Box!.Text!.Trim(),
            colorUser = Account_ColorUser_Box?.Text ?? string.Empty,
            avatar = pendingAvatar,
        };
    }

    private void ResetAccountPreview () {
        Account_Avatar_Host.Child = Avatar.Create(BuildAccountPreview(), 96);
    }

    private void AccountAvatar_OnPressed (object? sender, PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(Account_Avatar_Host).Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        OpenAvatarViewer(BuildAccountPreview(), pendingAvatar);
    }

    private void AccountText_Changed (object? sender, TextChangedEventArgs e) {
        if (loadingAccount || Account_Avatar_Host is null) return;
        ResetAccountPreview();
    }

    private async void AvatarChoose_OnClicked (object? sender, RoutedEventArgs e) {
        if (viewedAccount is not null) return;
        try {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
                Title = "Choose avatar",
                AllowMultiple = false,
                FileTypeFilter = new[] { FilePickerFileTypes.ImageAll },
            });
            if (files is null || files.Count == 0) return;

            await using Stream stream = await files[0].OpenReadAsync();
            using MemoryStream memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            byte[] bytes = memory.ToArray();

            if (bytes.Length == 0) {
                Account_Status_Text.Text = "Empty image";
                return;
            }

            pendingAvatar = Convert.ToBase64String(bytes);
            ResetAccountPreview();
            Account_Status_Text.Text = "Avatar ready — press Save";
        } catch (Exception ex) {
            Account_Status_Text.Text = $"Could not read image: {ex.Message}";
        }
    }

    private void AvatarReset_OnClicked (object? sender, RoutedEventArgs e) {
        if (viewedAccount is not null) return;
        pendingAvatar = string.Empty;
        ResetAccountPreview();
        Account_Status_Text.Text = "Avatar removed — press Save";
    }

    private void AccountSave_OnClicked (object? sender, RoutedEventArgs e) {
        if (viewedAccount is not null) return;
        string name = Account_Name_Box.Text?.Trim() ?? string.Empty;
        if (name.Length == 0) name = NetClient.instance.Config.login;
        if (name.Length > NetConfig.maxDisplayNameLength) {
            Account_Status_Text.Text = $"Name too long (max {NetConfig.maxDisplayNameLength})";
            return;
        }

        string colorUser = Account_ColorUser_Box.Text?.Trim() ?? string.Empty;
        string colorChat = Account_ColorChat_Box.Text?.Trim() ?? string.Empty;

        if (!VoidStyle.IsValidColor(colorUser)) {
            Account_Status_Text.Text = $"Invalid username color: {colorUser}";
            return;
        }
        if (!VoidStyle.IsValidColor(colorChat)) {
            Account_Status_Text.Text = $"Invalid message color: {colorChat}";
            return;
        }

        /// Optimistic local update; the host rebroadcasts the authoritative profile.
        ClientInfo? self = NetClient.instance.SelfInfo;
        if (self is not null) {
            self.name = name;
            self.avatar = pendingAvatar;
            self.colorUser = colorUser;
            self.colorChat = colorChat;
        }
        if (NetClient.instance.Config is not null) {
            NetClient.instance.Config.name = name;
            NetClient.instance.Config.Save();
        }

        NetClient.instance.UpdateProfile(name, pendingAvatar, colorUser, colorChat);
        UpdateAccountButton();
        ResetAccountPreview();
        if (selectedRoom is not null) RefreshMessages(resetScroll: false);
        Account_Status_Text.Text = "Saved";
    }

    private void Logout_OnClicked (object? sender, RoutedEventArgs e) {
        if (viewedAccount is not null) return;
        OpenConfirmDialog("Log out", "Are you sure you want to log out?", "Log out", () => {
            Account_Status_Text.Text = "Logging out...";
            Account_Logout_Button.IsEnabled = false;
            NetClient.instance.Logout();
        }, destructive: true, cancelSuccess: true);
    }


    // ---------------------------------------------------------------- input / send

    private void TextField_KeyDown (object? sender, KeyEventArgs e) {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        Send();
    }
    public void Send_OnClicked (object? sender, RoutedEventArgs e) {
        Send();
    }


    private async void Send () {
        if (!NetClient.instance.tcpClient.Connected) {
            NetClient.instance.LogWarning("! Not connected");
            return;
        }
        if (selectedRoom is null) {
            NetClient.instance.LogWarning("! No room selected");
            return;
        }

        string text = Text_TextField.Text!;
        if (string.IsNullOrEmpty(text)) return;

        string textTrimed = text.Trim();
        if (string.IsNullOrEmpty(textTrimed)) return;

        if (textTrimed[0] == '/') {
            string command = text.Substring(1);
            if (command.Length == 0) return;

            string[] parts = command.Split(" ");
            switch (parts[0]) {
                case "cls":
                    Console.Clear();
                    break;
                case "users":
                    NetClient.instance.Console_WriteUsers();
                    break;
                case "rooms":
                    NetClient.instance.Console_WriteRooms();
                    break;
                case "file": {
                        if (parts.Length < 2) return;

                        string path = command.Substring("file".Length+1);
                        if (!File.Exists(path)) return;

                        Text_TextField.Text = string.Empty;

                        Guid guidTarget = selectedRoom.guid;
                        await NetClient.instance.SendFile_Shared(NetClient.instance.tcpClient, path, guidTarget);
                        Status_Text.Text = string.Empty;

                        return;
                    }
                default:
                    return;
            }
            Text_TextField.Text = string.Empty;
            return;
        }

        Guid guid = selectedRoom.guid;

        Packet_Chat_Client packet_Message_Client = new Packet_Chat_Client(textTrimed, guid);
        await NetClient.instance.SendMessage_Shared(
        NetClient.instance.tcpClient, PacketTypes.Chat_Client, packet_Message_Client.ToJson().ToPayload());
        Text_TextField.Text = string.Empty;
    }


    // ---------------------------------------------------------------- status line

    CancellationTokenSource? MessageStatus_CTS;

    async void Server_Status_Received (string message) {
        if (!NetClient.instance.IsLoggedIn) {
            /// Refusal before the seamless auto-login completed.
            HandleLoginFailed(message);
            return;
        }

        if (!IsTypingNotice(message)) return;
        CancellationToken token = ResetStatusClearToken();
        SetStatus(message);
        await Status_Clear(token);
    }


    CancellationToken ResetStatusClearToken () {
        MessageStatus_CTS?.Cancel();
        MessageStatus_CTS?.Dispose();
        MessageStatus_CTS = new CancellationTokenSource();
        return MessageStatus_CTS.Token;
    }
    async Task Status_Clear (CancellationToken token) {
        try {
            await Task.Delay(WinLib.message_status_time, token);

            await Dispatcher.UIThread.InvokeAsync(() => {
                Status_Text.Text = string.Empty;
            });
        } catch (OperationCanceledException) {
            /// New message arrived (Ignore)
        }
    }


    // ---------------------------------------------------------------- rooms / messages

    private void Window_NavPointerPressed (object? sender, PointerPressedEventArgs e) {
        PointerUpdateKind kind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        if (kind == PointerUpdateKind.XButton1Pressed) {
            if (NavigateBack()) e.Handled = true;
        } else if (kind == PointerUpdateKind.XButton2Pressed) {
            if (NavigateForward()) e.Handled = true;
        }
    }


    private bool NavigationBlocked ()
        => Dialog_Overlay.IsVisible || Media_Overlay.IsVisible || Tabs_Overlay.IsVisible || UsersOverlay.IsVisible;


    private Room? FindRoomByGuid (Guid guid) {
        if (selectedRoom is not null && selectedRoom.guid == guid) return selectedRoom;
        foreach (Room room in NetClient.instance.Rooms)
            if (room?.guid == guid) return room;
        foreach (Room room in displayedRooms)
            if (room?.guid == guid) return room;
        return null;
    }


    /// Go back to the previously viewed room. Entries whose room no longer
    /// exists are skipped.
    public bool NavigateBack () {
        if (NavigationBlocked()) return false;
        Guid current = selectedRoom?.guid ?? Guid.Empty;
        while (navBack.Count > 0) {
            Guid targetGuid = navBack[^1];
            navBack.RemoveAt(navBack.Count - 1);
            if (targetGuid == current) continue;
            Room? target = FindRoomByGuid(targetGuid);
            if (target is null) continue;
            if (selectedRoom is not null && (navForward.Count == 0 || navForward[^1] != current))
                navForward.Add(current);
            navigatingHistory = true;
            try {
                RoomSelect(target);
            } finally {
                navigatingHistory = false;
            }
            return true;
        }
        return false;
    }


    /// Go forward to the room we came back from.
    public bool NavigateForward () {
        if (NavigationBlocked()) return false;
        Guid current = selectedRoom?.guid ?? Guid.Empty;
        while (navForward.Count > 0) {
            Guid targetGuid = navForward[^1];
            navForward.RemoveAt(navForward.Count - 1);
            if (targetGuid == current) continue;
            Room? target = FindRoomByGuid(targetGuid);
            if (target is null) continue;
            if (selectedRoom is not null && (navBack.Count == 0 || navBack[^1] != current))
                navBack.Add(current);
            navigatingHistory = true;
            try {
                RoomSelect(target);
            } finally {
                navigatingHistory = false;
            }
            return true;
        }
        return false;
    }


    void RoomSelect (Room? room) {
        if (room is null) {
            if (selectedRoom is not null && selectedMessagesChanged is not null)
                selectedRoom.Messages.CollectionChanged -= selectedMessagesChanged;

            selectedRoom = null;
            selectedMessagesChanged = null;

            displayedMessages = new ObservableCollection<Chat_Message>();
            displayedLastDate = null;
            ResetDisplayedMessages(null);
            UpdateSelectedRoomHeader();

            unseenMessages = 0;
            firstUnseenIndex = -1;
            pendingCenterIndex = -1;
            followedOffset = -1;
            resizeAnchorGuid = Guid.Empty;
            resizeAnchorTop = 0;
            resizePinBottom = false;
            resizeAnchorActive = false;
            settlingRoomScroll = false;
            scrollAtEnd = true;
            HideNewMessagesNote();
            return;
        }

        bool roomChanged = !ReferenceEquals(room, selectedRoom);
        if (!roomChanged) {
            UpdateSelectedRoomHeader();
            return;
        }

        if (!navigatingHistory) {
            if (selectedRoom is not null &&
                (navBack.Count == 0 || navBack[^1] != selectedRoom.guid))
                navBack.Add(selectedRoom.guid);
            navForward.Clear();
        }

        if (selectedRoom is not null) SaveRoomScrollState(selectedRoom);
        roomScrollStates.TryGetValue(room.guid, out RoomScrollState? restoreState);

        if (selectedRoom is not null && selectedMessagesChanged is not null)
            selectedRoom.Messages.CollectionChanged -= selectedMessagesChanged;

        selectedRoom = room;
        selectedMessagesChanged = Messages_Changed;
        room.Messages.CollectionChanged += selectedMessagesChanged;

        /// Build the date separators in a UI-only collection; Room.Messages
        /// stays raw, so separators can never drift or disappear mid-refresh.
        ResetDisplayedMessages(room, anchorGuid: restoreState is { AtEnd: false } ? restoreState.AnchorGuid : Guid.Empty);
        UpdateSelectedRoomHeader();

        if (!ReferenceEquals(Rooms_ListView.SelectedItem, room)) {
            selectingRoom = true;
            try {
                Rooms_ListView.SelectedItem = room;
            } finally {
                selectingRoom = false;
            }
        }

        unseenMessages = 0;
        firstUnseenIndex = -1;
        pendingCenterIndex = -1;
        followedOffset = -1;
        resizeAnchorGuid = Guid.Empty;
        resizeAnchorTop = 0;
        resizePinBottom = false;
        resizeAnchorActive = false;
        settlingRoomScroll = false;
        scrollAtEnd = true;
        HideNewMessagesNote();

        if (restoreState is null || restoreState.AtEnd) {
            ScrollMessagesToEndSync();
        } else {
            RestoreRoomScroll(restoreState);
        }
    }


    private void SaveRoomScrollState (Room room) {
        if (messagesScrollViewer is null) return;
        /// Switching away before an interrupted restore finished: keep the
        /// saved target rather than capturing the transient intermediate frame.
        if (resizeAnchorActive && resizeAnchorGuid != Guid.Empty &&
            roomScrollStates.TryGetValue(room.guid, out RoomScrollState? pending) &&
            !pending.AtEnd && pending.AnchorGuid == resizeAnchorGuid)
            return;

        ScrollViewer viewer = messagesScrollViewer;
        double max = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
        RoomScrollState state = new RoomScrollState {
            Offset = Math.Clamp(viewer.Offset.Y, 0, max),
        };
        if (settlingRoomScroll || resizePinBottom || scrollAtEnd || max - state.Offset <= scrollEndEpsilon) {
            state.AtEnd = true;
        } else if (CaptureScrollAnchor(out Guid guid, out double top)) {
            state.AnchorGuid = guid;
            state.AnchorTop = top;
        } else if (resizeAnchorGuid != Guid.Empty && FindDisplayedIndex(resizeAnchorGuid) >= 0) {
            state.AnchorGuid = resizeAnchorGuid;
            state.AnchorTop = resizeAnchorTop;
        }
        roomScrollStates[room.guid] = state;
    }


    /// Restore a non-end scroll position saved for this room, keeping the
    /// same message at the same viewport offset once layout settles.
    private void RestoreRoomScroll (RoomScrollState state) {
        if (messagesScrollViewer is null) return;
        ScrollViewer viewer = messagesScrollViewer;

        settlingRoomScroll = false;
        resizePinBottom = false;
        resizeAnchorGuid = state.AnchorGuid;
        resizeAnchorTop = state.AnchorTop;
        resizeAnchorActive = state.AnchorGuid != Guid.Empty;
        scrollAtEnd = false;

        programmaticScroll = true;
        try {
            Messages_ListView.UpdateLayout();
            viewer.UpdateLayout();
            double max = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
            viewer.Offset = new Vector(viewer.Offset.X, Math.Clamp(state.Offset, 0, max));
            Messages_ListView.UpdateLayout();
            viewer.UpdateLayout();
            if (resizeAnchorActive) RestoreResizeAnchor(0);
        } finally {
            programmaticScroll = false;
        }

        if (resizeAnchorActive && resizeAnchorGuid != Guid.Empty &&
            FindDisplayedIndex(resizeAnchorGuid) >= 0) {
            resizeAnchorActive = true;
            ScheduleAnchorRestore();
            /// Once the room's layout has settled, stop treating further
            /// scroll input as a resize correction.
            roomRestorePending = true;
            Dispatcher.UIThread.Post(() => {
                if (!roomRestorePending) return;
                roomRestorePending = false;
                RestoreResizeAnchor(0);
                if (roomRestorePending) return;
                if (resizeAnchorActive) {
                    resizeAnchorActive = false;
                    scrollAtEnd = IsAtEnd();
                    RememberScrollAnchor();
                }
            }, DispatcherPriority.Background);
        } else {
            resizeAnchorActive = false;
            scrollAtEnd = IsAtEnd();
            RememberScrollAnchor();
        }
    }


    /// Reset the list to a bounded window of messages. With a plain
    /// StackPanel every realized row keeps its measured height, so scrolling
    /// never re-estimates image rows; older history is loaded in chunks as
    /// the user scrolls near the top.
    private void ResetDisplayedMessages (Room? room, Guid? anchorGuid = null, bool keepWindow = false) {
        resizeAnchorActive = false;
        resizePinBottom = false;
        int previousStart = displayedStartRawIndex;
        displayedFirstDate = null;
        displayedStartRawIndex = -1;
        if (messagesScrollViewer is not null) {
            bool wasProgrammatic = programmaticScroll;
            programmaticScroll = true;
            try {
                messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, 0);
            } finally {
                programmaticScroll = wasProgrammatic;
            }
        }
        Messages_ListView.ItemsSource = null;
        int startRawIndex = -1;
        if (room is not null) {
            if (keepWindow && previousStart >= 0) {
                startRawIndex = previousStart;
            } else if (anchorGuid is { } requestedAnchor && requestedAnchor != Guid.Empty) {
                int anchorRaw = FindRawMessageIndex(room, requestedAnchor);
                if (anchorRaw >= 0) {
                    /// Keep some context before the restored anchor visible.
                    int window = FindWindowStartRawIndex(room, anchorRaw + 1, messageWindowContext);
                    startRawIndex = window;
                }
            }
        }
        displayedMessages = room is null
            ? new ObservableCollection<Chat_Message>()
            : BuildDisplayMessages(room, startRawIndex);
        Messages_ListView.ItemsSource = displayedMessages;
    }


    /// Runtime notices (connected / disconnected / server lost) stay in the
    /// room data but are not shown as chat messages; typing notices are.
    private static bool IsDisplayableMessage (Chat_Message? message) {
        if (message is null || message is Chat_Message_TimeStamp) return false;
        if (message is Packet_ServerMessage_Runtime runtime)
            return runtime.Message?.Contains("typing", StringComparison.OrdinalIgnoreCase) == true;
        return true;
    }


    /// Index of the first non-timestamp message in the latest window.
    private static int FindWindowStartRawIndex (Room room, int endExclusive, int maxMessages) {
        int count = 0;
        for (int i = endExclusive - 1; 0 <= i; i--) {
            if (!IsDisplayableMessage(room.Messages[i])) continue;
            count++;
            if (count >= maxMessages) return i;
        }
        return 0;
    }


    private static int FindRawMessageIndex (Room room, Guid guid) {
        if (guid == Guid.Empty) return -1;
        for (int i = 0; i < room.Messages.Count; i++) {
            Chat_Message? message = room.Messages[i];
            if (!IsDisplayableMessage(message)) continue;
            if (message.guid == guid) return i;
        }
        return -1;
    }


    private static int NormalizeRawStart (Room room, int startRawIndex) {
        if (startRawIndex < 0) startRawIndex = FindWindowStartRawIndex(room, room.Messages.Count, messageWindowInitial);
        startRawIndex = Math.Clamp(startRawIndex, 0, room.Messages.Count);
        while (startRawIndex < room.Messages.Count && !IsDisplayableMessage(room.Messages[startRawIndex]))
            startRawIndex++;
        return startRawIndex;
    }


    private ObservableCollection<Chat_Message> BuildDisplayMessages (Room room, int startRawIndex = -1) {
        int normalizedStart = NormalizeRawStart(room, startRawIndex);
        List<Chat_Message> list = BuildDisplayRange(room, normalizedStart, room.Messages.Count,
            out DateTime? firstDate, out int firstMessageIndex, out DateTime? lastDate);
        displayedStartRawIndex = firstMessageIndex;
        displayedFirstDate = firstDate;
        displayedLastDate = lastDate;
        return new ObservableCollection<Chat_Message>(list);
    }


    private List<Chat_Message> BuildDisplayRange (Room room, int startRawIndex, int endExclusive,
        out DateTime? firstDate, out int firstMessageIndex, out DateTime? lastDate) {
        List<Chat_Message> list = new List<Chat_Message>();
        DateTime? previousDate = null;
        firstDate = null;
        firstMessageIndex = -1;
        endExclusive = Math.Clamp(endExclusive, 0, room.Messages.Count);
        for (int i = Math.Clamp(startRawIndex, 0, room.Messages.Count); i < endExclusive; i++) {
            Chat_Message message = room.Messages[i];
            if (!IsDisplayableMessage(message)) continue;
            DateTime date = NetConfig.long_time(message.timestamp).Date;
            if (previousDate is null || date != previousDate.Value) {
                list.Add(new Chat_Message_TimeStamp(message.timestamp));
                previousDate = date;
            }
            if (firstDate is null) {
                firstDate = date;
                firstMessageIndex = i;
            }
            list.Add(message);
        }
        lastDate = previousDate;
        return list;
    }


    /// Prepend the next older chunk of history while keeping the top visible
    /// message under the same pixel.
    private void LoadOlderMessages () {
        if (selectedRoom is null || messagesScrollViewer is null || loadingOlderMessages) return;
        Room room = selectedRoom;
        if (displayedStartRawIndex <= 0) return;

        int newStart = NormalizeRawStart(room, FindWindowStartRawIndex(room, displayedStartRawIndex, messageWindowChunk));
        if (newStart >= displayedStartRawIndex) {
            newStart = NormalizeRawStart(room, 0);
            if (newStart >= displayedStartRawIndex) return;
        }

        List<Chat_Message> older = BuildDisplayRange(room, newStart, displayedStartRawIndex,
            out _, out _, out _);
        if (older.Count == 0) return;
        DateTime? existingFirst = displayedFirstDate;
        if (existingFirst is not null) {
            for (int i = 0; i < older.Count; i++) {
                if (older[i] is Chat_Message_TimeStamp ts &&
                    NetConfig.long_time(ts.timestamp).Date == existingFirst.Value) {
                    older.RemoveAt(i);
                    break;
                }
            }
        }
        if (older.Count == 0) return;

        ScrollViewer viewer = messagesScrollViewer;
        bool hasAnchor = CaptureScrollAnchor(out Guid anchorGuid, out double anchorTop);
        double oldOffset = viewer.Offset.Y;
        double oldMax = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
        bool wasProgrammatic = programmaticScroll;
        loadingOlderMessages = true;
        programmaticScroll = true;
        try {
            List<Chat_Message> combined = new List<Chat_Message>(older.Count + displayedMessages.Count);
            combined.AddRange(older);
            combined.AddRange(displayedMessages);
            displayedMessages = new ObservableCollection<Chat_Message>(combined);
            Messages_ListView.ItemsSource = displayedMessages;
            Messages_ListView.UpdateLayout();
            viewer.UpdateLayout();

            double maxOffset = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
            double addedHeight = Math.Max(0, maxOffset - oldMax);
            double target = oldOffset + addedHeight;
            if (hasAnchor) {
                int anchorIndex = FindDisplayedIndex(anchorGuid);
                Control? container = anchorIndex >= 0 ? Messages_ListView.ContainerFromIndex(anchorIndex) : null;
                Point? top = container?.TranslatePoint(new Point(0, 0), viewer);
                if (top is not null) target = oldOffset + (top.Value.Y - anchorTop);
            }
            target = Math.Clamp(target, 0, maxOffset);
            viewer.Offset = new Vector(viewer.Offset.X, target);
            if (followedOffset >= 0) followedOffset += addedHeight;
            if (firstUnseenIndex >= 0) firstUnseenIndex += older.Count;
            if (pendingCenterIndex >= 0) pendingCenterIndex += older.Count;

            displayedStartRawIndex = newStart;
            DateTime? firstDate = null;
            foreach (Chat_Message item in older) {
                if (item is Chat_Message_TimeStamp) continue;
                firstDate = NetConfig.long_time(item.timestamp).Date;
                break;
            }
            if (firstDate is not null) displayedFirstDate = firstDate;
        } finally {
            programmaticScroll = wasProgrammatic;
            loadingOlderMessages = false;
        }
    }


    /// Synchronous version used when switching rooms: lay out, jump to the
    /// end in the same UI pass, so no frame is ever rendered at the old
    /// scroll position.
    private void ScrollMessagesToEndSync () {
        if (messagesScrollViewer is null || selectedRoom is null) return;
        Room room = selectedRoom;

        /// Keep pinning to the end while the virtualized list settles its
        /// extent after the switch; cleared by any user scroll.
        settlingRoomScroll = true;
        resizePinBottom = false;
        resizeAnchorActive = false;
        scrollAtEnd = true;
        resizeAnchorGuid = Guid.Empty;
        resizeAnchorTop = 0;

        programmaticScroll = true;
        try {
            Messages_ListView.UpdateLayout();
            messagesScrollViewer.UpdateLayout();

            if (displayedMessages.Count == 0) {
                messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, 0);
                followedOffset = 0;
            } else {
                double maxOffset = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
                messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, maxOffset);
                followedOffset = maxOffset;
                Messages_ListView.UpdateLayout();

                /// Extent can grow once the last virtualized rows are measured.
                double maxOffsetAfter = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
                if (Math.Abs(maxOffsetAfter - maxOffset) > 0.5 ||
                    Math.Abs(messagesScrollViewer.Offset.Y - maxOffsetAfter) > 0.5) {
                    messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, maxOffsetAfter);
                    followedOffset = maxOffsetAfter;
                }
            }
        } finally {
            programmaticScroll = false;
        }

        SchedulePinToBottom(room);
    }


    /// Pin to the last message once layout has finished, and keep re-pinning
    /// as the virtualized list refines its extent. A single post can run
    /// before the first full measure (notably on startup).
    private void SchedulePinToBottom (Room? room = null) {
        if (pinScheduled) return;
        pinScheduled = true;
        Dispatcher.UIThread.Post(() => {
            pinScheduled = false;
            if (messagesScrollViewer is null) return;
            if (!settlingRoomScroll && !resizePinBottom) return;
            /// Pin whatever room is selected now: a pin scheduled for the
            /// previous room must not swallow the pin for a room switch that
            /// happened before this callback ran.
            PinMessagesToBottom();
        }, DispatcherPriority.Render);
    }


    private void Messages_Changed (object? sender, NotifyCollectionChangedEventArgs e) {
        Room? room = selectedRoom;
        if (room is null) return;

        if (e.Action == NotifyCollectionChangedAction.Add &&
            e.NewItems is { Count: 1 } &&
            e.NewItems[0] is Chat_Message added &&
            added is not Chat_Message_TimeStamp) {
            /// Decide on the socket thread, mutate the UI collection on the UI thread.
            Dispatcher.UIThread.Post(() => HandleMessageAdded(room, added));
        } else if (e.Action == NotifyCollectionChangedAction.Replace &&
                   e.NewItems is { Count: 1 } &&
                   e.NewItems[0] is Chat_Message replacement &&
                   replacement is not Chat_Message_TimeStamp) {
            Dispatcher.UIThread.Post(() => HandleMessageReplaced(room, replacement));
        } else if (e.Action == NotifyCollectionChangedAction.Remove &&
                   e.OldItems is { Count: 1 } &&
                   e.OldItems[0] is Chat_Message removed &&
                   removed is not Chat_Message_TimeStamp) {
            Dispatcher.UIThread.Post(() => HandleMessageRemoved(room, removed));
        }
    }


    private void HandleMessageAdded (Room room, Chat_Message added) {
        if (!ReferenceEquals(room, selectedRoom)) return;
        if (!IsDisplayableMessage(added)) return;

        /// RefreshMessages may have already rebuilt the UI list with this message.
        for (int i = displayedMessages.Count - 1; 0 <= i; i--) {
            Chat_Message existing = displayedMessages[i];
            if (existing is Chat_Message_TimeStamp) continue;
            if (ReferenceEquals(existing, added) ||
                (existing.guid != Guid.Empty && existing.guid == added.guid))
                return;
        }

        DateTime date = NetConfig.long_time(added.timestamp).Date;
        if (displayedLastDate is null || date != displayedLastDate.Value) {
            displayedMessages.Add(new Chat_Message_TimeStamp(added.timestamp));
            displayedLastDate = date;
        }
        displayedMessages.Add(added);

        int addedIndex = displayedMessages.Count - 1;
        OnNewMessage(addedIndex);
    }


    private void HandleMessageReplaced (Room room, Chat_Message replacement) {
        if (!ReferenceEquals(room, selectedRoom)) return;

        int index = FindDisplayedIndex(replacement.guid);
        if (index < 0) return;

        bool wasFollowing = IsFollowing();
        double oldOffset = messagesScrollViewer?.Offset.Y ?? 0;

        programmaticScroll = true;
        try {
            displayedMessages[index] = replacement;
            Messages_ListView.UpdateLayout();
            if (messagesScrollViewer is not null) {
                double maxOffset = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
                double target = wasFollowing ? maxOffset : Math.Clamp(oldOffset, 0, maxOffset);
                messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, target);
                if (wasFollowing) followedOffset = target;
            }
        } finally {
            programmaticScroll = false;
        }
    }


    private void HandleMessageRemoved (Room room, Chat_Message removed) {
        if (!ReferenceEquals(room, selectedRoom)) return;

        int index = FindDisplayedIndex(removed.guid);
        if (index < 0) return;

        bool wasFollowing = IsFollowing();
        double oldOffset = messagesScrollViewer?.Offset.Y ?? 0;

        programmaticScroll = true;
        try {
            displayedMessages.RemoveAt(index);

            /// Drop the date separator that belonged only to the removed message.
            if (index > 0 && displayedMessages[index - 1] is Chat_Message_TimeStamp &&
                (index >= displayedMessages.Count || displayedMessages[index] is Chat_Message_TimeStamp)) {
                displayedMessages.RemoveAt(index - 1);
                index--;
            }

            /// Recompute the tail date so a time separator is added correctly
            /// when a new message arrives on a later day.
            DateTime? lastDate = null;
            for (int i = displayedMessages.Count - 1; 0 <= i; i--) {
                Chat_Message message = displayedMessages[i];
                if (!IsDisplayableMessage(message)) continue;
                lastDate = NetConfig.long_time(message.timestamp).Date;
                break;
            }
            displayedLastDate = lastDate;

            Messages_ListView.UpdateLayout();
            if (messagesScrollViewer is not null) {
                double maxOffset = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
                double target = wasFollowing ? maxOffset : Math.Clamp(oldOffset, 0, maxOffset);
                messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, target);
                if (wasFollowing) followedOffset = target;
            }
        } finally {
            programmaticScroll = false;
        }
    }


    private int FindDisplayedIndex (Guid guid) {
        if (guid == Guid.Empty) return -1;
        for (int i = 0; i < displayedMessages.Count; i++) {
            if (displayedMessages[i] is Chat_Message_TimeStamp) continue;
            if (displayedMessages[i].guid == guid) return i;
        }
        return -1;
    }


    /// A new message for the open room: follow it when the view is at
    /// (or near) the followed position, otherwise leave the view alone and show
    /// the "new messages" note.
    private void OnNewMessage (int addedIndex) {
        settlingRoomScroll = false;
        resizePinBottom = false;
        resizeAnchorActive = false;
        roomRestorePending = false;
        roomRestorePending = false;
        if (IsFollowing()) {
            unseenMessages = 0;
            firstUnseenIndex = -1;
            HideNewMessagesNote();

            /// A burst of new messages keeps the first one of the burst as
            /// the anchor, so it ends up at the centre of the view.
            if (pendingCenterIndex < 0) pendingCenterIndex = addedIndex;
            SchedulePendingCenter();
            return;
        }

        if (unseenMessages == 0) firstUnseenIndex = addedIndex;
        unseenMessages++;
        ShowNewMessagesNote();
    }


    private void SchedulePendingCenter () {
        if (centerScheduled) return;
        centerScheduled = true;
        Dispatcher.UIThread.Post(() => {
            centerScheduled = false;
            int index = pendingCenterIndex;
            pendingCenterIndex = -1;
            if (index >= 0) ScrollMessagesToEnd(index);
        }, DispatcherPriority.Background);
    }


    private void Messages_ScrollChanged (object? sender, ScrollChangedEventArgs e) {
        if (messagesScrollViewer is null) return;

        if (programmaticScroll) {
            scrollAtEnd = IsAtEnd();
            if (!resizeAnchorActive) RememberScrollAnchor();
            return;
        }

        bool viewportChanged = Math.Abs(e.ViewportDelta.X) > 0.01 || Math.Abs(e.ViewportDelta.Y) > 0.01;
        bool extentChanged = Math.Abs(e.ExtentDelta.X) > 0.01 || Math.Abs(e.ExtentDelta.Y) > 0.01;
        bool offsetChanged = Math.Abs(e.OffsetDelta.X) > 0.01 || Math.Abs(e.OffsetDelta.Y) > 0.01;
        bool userScroll = offsetChanged && (!extentChanged || IsUserScrollUp(e));
        /// Scrolling down to the end of the extent that existed before this
        /// event still counts as reaching the end even if the same layout
        /// pass refines the extent (virtualization, width reflow).
        if (selectedRoom is not null && !settlingRoomScroll && !resizePinBottom && !resizeAnchorActive &&
            !IsUserScrollUp(e) && e.OffsetDelta.Y > 0.5) {
            ScrollViewer viewer = messagesScrollViewer;
            double oldMax = Math.Max(0, (viewer.Extent.Height - e.ExtentDelta.Y) - (viewer.Viewport.Height - e.ViewportDelta.Y));
            if (oldMax > 0 && viewer.Offset.Y >= oldMax - scrollEndEpsilon)
                scrollAtEnd = true;
        }
        if (selectedRoom is not null) {
            if (viewportChanged) {
                HandleViewportResize(e);
            } else if (settlingRoomScroll) {
                /// Virtualized rows refine the extent after a room switch;
                /// keep the newest message clipped at the bottom edge.
                if (IsUserScrollUp(e)) {
                    settlingRoomScroll = false;
                    resizePinBottom = false;
                    resizeAnchorActive = false;
                    scrollAtEnd = false;
                    RememberScrollAnchor();
                } else if (extentChanged) {
                    SchedulePinToBottom();
                }
            } else if (resizePinBottom) {
                /// Same extent settling after a viewport resize.
                if (IsUserScrollUp(e) || (userScroll && !IsAtEnd())) {
                    resizePinBottom = false;
                    resizeAnchorActive = false;
                    scrollAtEnd = false;
                    RememberScrollAnchor();
                } else if (extentChanged) {
                    SchedulePinToBottom();
                }
            } else if (resizeAnchorActive) {
                /// Keep the pre-resize top message pinned through any
                /// follow-up layout / extent refinement passes.
                bool anchorUserScroll = userScroll || e.OffsetDelta.Y > 0.5;
                if (anchorUserScroll) {
                    resizeAnchorActive = false;
                    roomRestorePending = false;
                    resizePinBottom = false;
                    settlingRoomScroll = false;
                    scrollAtEnd = IsAtEnd();
                    if (scrollAtEnd) {
                        resizePinBottom = true;
                        PinMessagesToBottom();
                        SchedulePinToBottom();
                    } else {
                        RememberScrollAnchor();
                    }
                } else if (extentChanged || offsetChanged) {
                    ApplyResizeAnchorNow();
                    ScheduleAnchorRestore();
                }
            } else if (scrollAtEnd && extentChanged) {
                /// At the end, any extent refinement (width reflow, row
                /// realization, content growth) keeps us glued to the end
                /// unless the user actually scrolls up.
                if (IsUserScrollUp(e)) {
                    resizePinBottom = false;
                    scrollAtEnd = false;
                    RememberScrollAnchor();
                } else {
                    resizePinBottom = true;
                    PinMessagesToBottom();
                    SchedulePinToBottom();
                }
            } else if (!extentChanged && offsetChanged) {
                /// A non-programmatic offset move is the user scrolling.
                settlingRoomScroll = false;
                resizePinBottom = false;
            }
        }

        /// Never allow scrolling past the top/bottom into empty space
        /// (e.g. rubber-band/overscroll or stale extent after a room switch).
        double offsetY = messagesScrollViewer.Offset.Y;
        double maxOffset = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
        if (offsetY < 0 || offsetY > maxOffset) {
            double clamped = Math.Clamp(offsetY, 0, maxOffset);
            SetMessagesOffset(clamped);
        }

        if (IsNearBottom()) followedOffset = messagesScrollViewer.Offset.Y;

        if (!viewportChanged && !settlingRoomScroll && !resizePinBottom && !resizeAnchorActive)
            scrollAtEnd = IsAtEnd();

        if (IsFollowing()) {
            unseenMessages = 0;
            firstUnseenIndex = -1;
            HideNewMessagesNote();
        }

        if (!viewportChanged && !resizeAnchorActive) RememberScrollAnchor();

        if (!viewportChanged && !settlingRoomScroll && !resizePinBottom && !resizeAnchorActive &&
            messagesScrollViewer.Offset.Y <= loadOlderThreshold)
            LoadOlderMessages();
    }


    /// A negative offset move that is not caused by the extent shrinking is
    /// the user scrolling away from the end (virtualization may refine the
    /// extent in the same event, which is still a user scroll).
    private static bool IsUserScrollUp (ScrollChangedEventArgs e)
        => e.OffsetDelta.Y < -0.5 && e.ExtentDelta.Y >= -0.5;


    /// Resize keeps the view anchored: if it was at the end, stay clamped to
    /// the end; otherwise keep the top visible message under the same pixel.
    private void HandleViewportResize (ScrollChangedEventArgs e) {
        if (messagesScrollViewer is null) return;
        roomRestorePending = false;

        /// Latch from our own state rather than the event deltas: during a
        /// fast drag Avalonia can coalesce several layout passes into one
        /// event, so delta math made the result depend on resize speed.
        if (settlingRoomScroll || resizePinBottom || scrollAtEnd) {
            settlingRoomScroll = false;
            resizeAnchorActive = false;
            resizePinBottom = true;
            scrollAtEnd = true;
            PinMessagesToBottom();
            SchedulePinToBottom();
            return;
        }

        settlingRoomScroll = false;
        resizePinBottom = false;
        if (!resizeAnchorActive) {
            resizeAnchorActive = true;
            /// Keep the anchor captured before the resize sequence started;
            /// intermediate resize steps must not overwrite it.
            if (resizeAnchorGuid == Guid.Empty || FindDisplayedIndex(resizeAnchorGuid) < 0) {
                if (CaptureScrollAnchor(out Guid guid, out double top)) {
                    resizeAnchorGuid = guid;
                    resizeAnchorTop = top;
                }
            }
        }
        /// Correct on the resize event itself for responsive dragging, then
        /// verify again once layout finishes.
        ApplyResizeAnchorNow();
        ScheduleAnchorRestore();
    }


    /// Synchronous anchor correction for the common case where the anchor
    /// row is already realized. Does not force layout, so it is safe inside
    /// the ScrollChanged event.
    private void ApplyResizeAnchorNow () {
        if (messagesScrollViewer is null) return;
        if (!resizeAnchorActive || resizePinBottom || settlingRoomScroll) return;
        if (resizeAnchorGuid == Guid.Empty) return;
        int anchorIndex = FindDisplayedIndex(resizeAnchorGuid);
        if (anchorIndex < 0) return;
        Control? container = Messages_ListView.ContainerFromIndex(anchorIndex);
        if (container is null) return;
        ScrollViewer viewer = messagesScrollViewer;
        Point? top = container.TranslatePoint(new Point(0, 0), viewer);
        if (top is null) return;
        double newMax = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
        double target = viewer.Offset.Y + (top.Value.Y - resizeAnchorTop);
        target = Math.Clamp(target, 0, newMax);
        SetMessagesOffset(target);
        followedOffset = newMax;
    }


    private void ScheduleAnchorRestore () {
        if (anchorRestoreScheduled) return;
        anchorRestoreScheduled = true;
        Dispatcher.UIThread.Post(() => {
            anchorRestoreScheduled = false;
            RestoreResizeAnchor(0);
        }, DispatcherPriority.Render);
    }


    /// Put the message that was at the top before the resize back at the
    /// same viewport offset once layout has settled. Runs after layout, so
    /// the same final geometry is produced at any drag speed.
    private void RestoreResizeAnchor (int attempts) {
        if (messagesScrollViewer is null) return;
        if (!resizeAnchorActive || resizePinBottom || settlingRoomScroll) return;
        ScrollViewer viewer = messagesScrollViewer;
        if (resizeAnchorGuid == Guid.Empty) {
            RememberScrollAnchor();
            return;
        }
        int anchorIndex = FindDisplayedIndex(resizeAnchorGuid);
        if (anchorIndex < 0) {
            resizeAnchorActive = false;
            return;
        }

        Control? container = Messages_ListView.ContainerFromIndex(anchorIndex);
        if (container is null) {
            Messages_ListView.ScrollIntoView(anchorIndex);
            Messages_ListView.UpdateLayout();
            container = Messages_ListView.ContainerFromIndex(anchorIndex);
            if (container is null) {
                if (attempts < 4)
                    Dispatcher.UIThread.Post(() => RestoreResizeAnchor(attempts + 1), DispatcherPriority.Render);
                return;
            }
        }

        Point? top = container.TranslatePoint(new Point(0, 0), viewer);
        if (top is null) return;
        double newMax = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
        double target = viewer.Offset.Y + (top.Value.Y - resizeAnchorTop);
        target = Math.Clamp(target, 0, newMax);
        SetMessagesOffset(target);
        followedOffset = newMax;
    }


    private void PinMessagesToBottom () {
        if (messagesScrollViewer is null) return;
        double max = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
        resizeAnchorActive = false;
        resizeAnchorGuid = Guid.Empty;
        resizeAnchorTop = 0;
        SetMessagesOffset(max);
        followedOffset = max;
        scrollAtEnd = true;
    }


    private bool IsAtEnd () {
        if (messagesScrollViewer is null) return true;
        double max = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
        return max - messagesScrollViewer.Offset.Y <= scrollEndEpsilon;
    }


    private void SetMessagesOffset (double y) {
        if (messagesScrollViewer is null) return;
        if (Math.Abs(messagesScrollViewer.Offset.Y - y) <= 0.25) return;
        bool wasProgrammatic = programmaticScroll;
        programmaticScroll = true;
        try {
            messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, y);
        } finally {
            programmaticScroll = wasProgrammatic;
        }
    }


    /// Remember the top visible message for non-bottom resize anchoring.
    private void RememberScrollAnchor () {
        if (messagesScrollViewer is null) return;
        double maxOffset = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
        if (messagesScrollViewer.Offset.Y >= maxOffset - 1.0) {
            resizeAnchorGuid = Guid.Empty;
            resizeAnchorTop = 0;
            return;
        }
        if (CaptureScrollAnchor(out Guid guid, out double top)) {
            resizeAnchorGuid = guid;
            resizeAnchorTop = top;
        }
    }


    private bool IsFollowing () {
        if (messagesScrollViewer is null) return true;
        if (IsNearBottom()) return true;
        if (followedOffset < 0) return IsNearBottom();
        return messagesScrollViewer.Offset.Y >= followedOffset - 6;
    }


    private bool IsNearBottom () {
        if (messagesScrollViewer is null) return true;
        double distance = messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height - messagesScrollViewer.Offset.Y;
        return distance <= scrollBottomThreshold;
    }


    private void ShowNewMessagesNote () {
        NewMessages_Button.Content = unseenMessages == 1
            ? "↓ New message"
            : $"↓ New messages ({unseenMessages})";
        NewMessages_Button.IsVisible = true;
    }


    private void HideNewMessagesNote () => NewMessages_Button.IsVisible = false;


    private void NewMessages_OnClicked (object? sender, RoutedEventArgs e) {
        unseenMessages = 0;
        HideNewMessagesNote();
        int index = firstUnseenIndex;
        firstUnseenIndex = -1;
        ScrollMessagesToEnd(index >= 0 ? (int?)index : null);
    }


    /// Scroll so the given message (default: newest) sits at the vertical
    /// centre of the view frame, clamped so there is never empty space below
    /// the last message.
    private void ScrollMessagesToEnd (int? targetIndex = null) {
        settlingRoomScroll = false;
        resizePinBottom = false;
        resizeAnchorActive = false;
        roomRestorePending = false;
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => ScrollMessagesToEnd(targetIndex));
            return;
        }

        Dispatcher.UIThread.Post(() => {
            if (messagesScrollViewer is null || selectedRoom is null) return;

            int lastIndex = displayedMessages.Count - 1;
            if (lastIndex < 0) return;
            int index = targetIndex ?? lastIndex;
            if (index < 0 || index > lastIndex) index = lastIndex;

            if (index == lastIndex)
                Messages_ListView.ScrollToEnd(false);
            else
                Messages_ListView.ScrollIntoView(index);

            CenterMessage(index);
        }, DispatcherPriority.Background);
    }


    private void CenterMessage (int index, int attempts = 2) {
        if (messagesScrollViewer is null || selectedRoom is null) return;
        settlingRoomScroll = false;
        resizePinBottom = false;
        resizeAnchorActive = false;
        roomRestorePending = false;
        if (index < 0 || index >= displayedMessages.Count) return;

        Control? container = Messages_ListView.ContainerFromIndex(index);
        if (container is null) {
            /// Virtualized container not realized yet: bring it into view and
            /// retry after the next layout pass.
            if (attempts > 0) {
                Messages_ListView.ScrollIntoView(index);
                Dispatcher.UIThread.Post(() => CenterMessage(index, attempts - 1), DispatcherPriority.Background);
            } else {
                followedOffset = messagesScrollViewer.Offset.Y;
            }
            return;
        }

        Point? top = container.TranslatePoint(new Point(0, 0), messagesScrollViewer);
        if (top is null) return;

        double viewport = messagesScrollViewer.Viewport.Height;
        double targetOffset = messagesScrollViewer.Offset.Y + top.Value.Y + container.Bounds.Height / 2 - viewport / 2;
        double maxOffset = Math.Max(0, messagesScrollViewer.Extent.Height - viewport);
        /// Clamping to maxOffset keeps the newest message flush with the
        /// bottom of the frame instead of leaving an empty gap beneath it.
        targetOffset = Math.Clamp(targetOffset, 0, maxOffset);

        programmaticScroll = true;
        try {
            messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, targetOffset);
            followedOffset = targetOffset;
            scrollAtEnd = IsAtEnd();
        } finally {
            programmaticScroll = false;
        }
    }


    /// Rebuild message controls (colors / avatars / downloaded files changed)
    /// in one UI pass, keeping the same message at the top of the viewport.
    private void RefreshMessages (bool resetScroll) {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => RefreshMessages(resetScroll));
            return;
        }
        if (selectedRoom is null) return;

        if (resetScroll) {
            programmaticScroll = true;
            try {
                ResetDisplayedMessages(selectedRoom);
                ScrollMessagesToEndSync();
            } finally {
                programmaticScroll = false;
            }
            return;
        }

        settlingRoomScroll = false;
        resizePinBottom = false;
        resizeAnchorActive = false;
        roomRestorePending = false;
        bool wasFollowing = IsFollowing() || IsNearBottom();
        double oldOffset = messagesScrollViewer?.Offset.Y ?? 0;
        double oldFollowed = followedOffset;
        Guid anchorGuid = Guid.Empty;
        double anchorTop = 0;
        bool hasAnchor = !wasFollowing && CaptureScrollAnchor(out anchorGuid, out anchorTop);

        programmaticScroll = true;
        try {
            ResetDisplayedMessages(selectedRoom, keepWindow: true);
            Messages_ListView.UpdateLayout();

            if (messagesScrollViewer is not null) {
                double maxOffset = Math.Max(0, messagesScrollViewer.Extent.Height - messagesScrollViewer.Viewport.Height);
                double target = oldOffset;
                if (wasFollowing) {
                    target = maxOffset;
                } else if (hasAnchor) {
                    int anchorIndex = FindDisplayedIndex(anchorGuid);
                    Control? container = anchorIndex >= 0 ? Messages_ListView.ContainerFromIndex(anchorIndex) : null;
                    Point? top = container?.TranslatePoint(new Point(0, 0), messagesScrollViewer);
                    if (top is not null) target = top.Value.Y - anchorTop;
                }
                target = Math.Clamp(target, 0, maxOffset);
                messagesScrollViewer.Offset = new Vector(messagesScrollViewer.Offset.X, target);
                followedOffset = wasFollowing ? target : oldFollowed;
                scrollAtEnd = IsAtEnd();
            }
        } finally {
            programmaticScroll = false;
        }
    }


    private bool CaptureScrollAnchor (out Guid anchorGuid, out double anchorTop) {
        anchorGuid = Guid.Empty;
        anchorTop = 0;
        if (messagesScrollViewer is null) return false;

        bool found = false;
        double bestTop = double.PositiveInfinity;
        foreach (ListBoxItem container in Messages_ListView.GetVisualDescendants().OfType<ListBoxItem>()) {
            if (container.DataContext is not Chat_Message message || message is Chat_Message_TimeStamp) continue;
            if (message.guid == Guid.Empty) continue;

            Point? top = container.TranslatePoint(new Point(0, 0), messagesScrollViewer);
            if (top is null) continue;
            if (top.Value.Y + container.Bounds.Height <= 0) continue;

            if (top.Value.Y < bestTop) {
                bestTop = top.Value.Y;
                anchorGuid = message.guid;
                found = true;
            }
        }

        if (!found) return false;
        anchorTop = bestTop;
        return true;
    }


    void OnDragOver (object? sender, DragEventArgs e) {
        var files = e.DataTransfer.TryGetFiles();
        e.DragEffects = files is { Length: > 0 } ? DragDropEffects.Copy : DragDropEffects.None;
    }
    async void OnDrop (object? sender, DragEventArgs e) {
        var files = e.DataTransfer.TryGetFiles();
        if (files is not null) {
            if (0 < files.Length) {
                string path = files[0].Path.LocalPath;
                Text_TextField.Text = NetConfig.command_file_embed(path);
            }
        }
    }


    private static void RunOnUI (Action action) {
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }

}
