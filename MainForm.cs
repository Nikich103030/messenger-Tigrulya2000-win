using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Tigrulya2000
{
    internal sealed class MainForm : Form
    {
        private sealed class CenteredButton : Button
        {
            public CenteredButton()
            {
                FlatStyle = FlatStyle.Standard;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                ButtonState state = !Enabled
                    ? ButtonState.Inactive
                    : Capture && (Control.MouseButtons & MouseButtons.Left) != 0
                        ? ButtonState.Pushed
                        : ButtonState.Normal;
                using (SolidBrush background = new SolidBrush(Enabled ? BackColor : SystemColors.Control))
                    e.Graphics.FillRectangle(background, ClientRectangle);
                ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle,
                    state == ButtonState.Pushed ? Border3DStyle.Sunken : Border3DStyle.Raised);

                Rectangle textBounds = ClientRectangle;
                textBounds.Inflate(-3, -3);
                TextRenderer.DrawText(e.Graphics, Text, Font, textBounds,
                    Enabled ? ForeColor : SystemColors.GrayText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding);

                if (Focused && ShowFocusCues)
                {
                    Rectangle focusBounds = ClientRectangle;
                    focusBounds.Inflate(-4, -4);
                    ControlPaint.DrawFocusRectangle(e.Graphics, focusBounds);
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                Invalidate();
            }
        }

        private static readonly string[] ThemeKeys = new string[] {
            "header_bg", "header_title", "header_subtitle", "body_bg", "nav_bg",
            "win_title_bg", "win_title_fg", "panel_bg", "link_color", "chat_bg",
            "chat_text", "chat_user", "user_badge_bg"
        };
        private static readonly string[] ThemeLabels = new string[] {
            "Шапка", "Заголовок", "Подзаголовок", "Фон", "Меню",
            "Заголовки окон", "Текст заголовков", "Панели", "Ссылки",
            "Фон чата", "Текст чата", "Имена в чате", "Бейдж"
        };

        private readonly string configFile;
        private readonly string credentialsFile;
        private string configWarning;
        private CheckBox rememberPasswordCheckBox;
        private CheckBox notifyGeneralCheckBox;
        private CheckBox notifyPrivateCheckBox;
        private CheckBox notifyRequestsCheckBox;
        private CheckBox minimizeToTrayCheckBox;
        private NotifyIcon trayIcon;
        private ContextMenu trayMenu;
        private bool trayExitRequested;
        private bool selectingPreset;
        private int lastUnreadPrivate = -1;
        private int lastIncomingRequests = -1;
        private bool chatLoaded;
        private string pendingNotificationTarget = "";
        private int pendingNotificationUserId;
        private bool notifyGeneral = true;
        private bool notifyPrivate = true;
        private bool notifyRequests = true;
        private bool minimizeToTray = true;
        private Label themeHeading;
        private Label notificationHeading;
        private const int SettingsThemeOffset = 180;
        private const int PresetCount = 6;
        private string serverUrl;
        private string token = "";
        private string username = "";
        private Dictionary<string, object> profile;
        private Dictionary<string, object> activeTheme;
        private readonly List<Dictionary<string, object>> chatMessages = new List<Dictionary<string, object>>();
        private readonly List<int> chatMessageStarts = new List<int>();
        private readonly List<int> chatMessageEnds = new List<int>();
        private readonly List<int> pmMessageStarts = new List<int>();
        private readonly List<int> pmMessageEnds = new List<int>();
        private readonly List<Dictionary<string, object>> pmMessages = new List<Dictionary<string, object>>();
        private readonly System.Windows.Forms.Timer chatTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer pmTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer refreshTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer statusTimer = new System.Windows.Forms.Timer();
        private long lastChatId;
        private long lastPmId;
        private int pmUserId;
        private string pmUsername = "";
        private bool chatBusy;
        private bool chatSendBusy;
        private bool pmBusy;
        private bool pmSendBusy;
        private bool refreshBusy;
        private bool authBusy;
        private bool updatingFriends;
        private bool fullScreen;
        private Rectangle windowedBounds;
        private FormBorderStyle windowedBorderStyle;
        private FormWindowState windowedState;
        private long contextChatMessageId;
        private int sessionVersion;
        private Dictionary<string, object> replyTo;
        private Dictionary<string, object> pmReplyTo;
        private Dictionary<string, object> foundProfile;
        private string foundPin = "";
        private int pinSearchVersion;

        private TextBox serverBox;
        private Label brandLabel;
        private TextBox loginNameBox;
        private TextBox loginPasswordBox;
        private TextBox registerNameBox;
        private TextBox registerPasswordBox;
        private TextBox registerConfirmBox;
        private Label loginMessage;
        private Label loginNote;
        private Panel loginPanel;
        private Panel loginContent;
        private Panel workspaceHeader;
        private TableLayoutPanel workspaceLayout;
        private GroupBox serverGroup;
        private GroupBox friendsSearchGroup;
        private GroupBox loginGroup;
        private GroupBox registerGroup;
        private Button authModeButton;
        private bool registrationMode;
        private TabControl tabs;
        private Label appStatus;
        private Button logoutButton;
        private Button fullScreenButton;
        private RichTextBox chatLog;
        private ContextMenu chatContextMenu;
        private MenuItem replyToMessageMenuItem;
        private MenuItem copyChatSelectionMenuItem;
        private TextBox chatInput;
        private Label replyLabel;
        private Label pmTitle;
        private RichTextBox pmLog;
        private TextBox pmInput;
        private ListBox friendsList;
        private ListBox incomingList;
        private ListBox outgoingList;
        private ListBox pmFriendsList;
        private Button acceptRequestButton;
        private Button declineRequestButton;
        private Button removeFriendButton;
        private Button cancelRequestButton;
        private TextBox pinBox;
        private Label pinCaption;
        private Button findPinButton;
        private Label searchResult;
        private Button searchAction;
        private TextBox profileStatus;
        private TextBox profileAbout;
        private Label profileIdentity;
        private Label profilePin;
        private PictureBox profileAvatar;
        private Label profileAvatarPlaceholder;
        private Button profileAvatarUpload;
        private Button profileAvatarDelete;
        private bool profileAvatarBusy;
        private string shownAvatarPath = "";
        private int avatarImageVersion;
        private Label profilePresence;
        private Label profileStatusSummary;
        private Label profileBirthSummary;
        private Label profileAboutSummary;
        private bool profilePageResizing;
        private TextBox profileBirthDate;
        private CheckBox profileShowPin;
        private TableLayoutPanel profileEditor;
        private LinkLabel profileEditLink;
        private LinkLabel profilePmLink;
        private int profilePmUserId;
        private bool profileEditing;
        private ListBox profilePosts;
        private TextBox profilePostText;
        private TextBox profilePostInput;
        private Button profilePostButton;
        private ContextMenu profilePostMenu;
        private Button profilePostRestore;
        private readonly Stack<string> deletedProfilePosts = new Stack<string>();
        private int profileUndoVersion;
        private Button profileSaveButton;
        private Button ownProfileButton;
        private TableLayoutPanel profileLayout;
        private bool viewingFriendProfile;
        private bool profilePostBusy;
        private int profileViewVersion;
        private int profileOpenVersion;
        private Button friendProfileButton;
        private ComboBox presetBox;
        private Label presetLabel;
        private readonly TextBox[] themeBoxes = new TextBox[13];
        private readonly Label[] themeLabels = new Label[13];
        private readonly Panel[] themeSwatches = new Panel[13];
        private Button saveThemeButton;
        private Button resetThemeButton;
        private Button generateThemeButton;
        private Label themeHint;
        private Label notificationsLabel;
        private readonly Random random = new Random();

        private delegate void ApiCallback(ApiResult result);

        public MainForm()
        {
            Text = "Tigrulya2000 " + ClientVersion.Display;
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (ArgumentException) { }
            catch (Win32Exception) { }
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Tahoma", 8.25f);
            BackColor = SystemColors.Control;
            configFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Tigrulya2000\\client.ini");
            credentialsFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Tigrulya2000\\credentials.dat");
            serverUrl = LoadServerUrl();
            activeTheme = DefaultTheme();

            LoadClientOptions();
            BuildLogin();
            chatTimer.Interval = 2000;
            chatTimer.Tick += new EventHandler(PollChat);
            pmTimer.Interval = 3000;
            pmTimer.Tick += new EventHandler(PollPrivateMessages);
            refreshTimer.Interval = 10000;
            refreshTimer.Tick += new EventHandler(RefreshAccountData);
            statusTimer.Interval = 3000;
            statusTimer.Tick += delegate
            {
                statusTimer.Stop();
                if (appStatus != null) ShowStatus("");
            };
            Disposed += delegate { statusTimer.Dispose(); };
            FormClosed += new FormClosedEventHandler(OnFormClosed);
        }

        private string ClientOptionsFile
        {
            get { return Path.Combine(Path.GetDirectoryName(configFile), "preferences.ini"); }
        }

        private void LoadClientOptions()
        {
            try
            {
                if (!File.Exists(ClientOptionsFile)) return;
                string[] values = File.ReadAllLines(ClientOptionsFile);
                if (values.Length < 3 || values.Length > 4) return;
                notifyGeneral = values[0] != "0";
                notifyPrivate = values[1] != "0";
                notifyRequests = values.Length < 4 || values[2] != "0";
                minimizeToTray = values.Length < 4 ? true : values[3] != "0";
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
        }

        private void ClientOptionChanged(object sender, EventArgs e)
        {
            notifyGeneral = notifyGeneralCheckBox.Checked;
            notifyPrivate = notifyPrivateCheckBox.Checked;
            notifyRequests = notifyRequestsCheckBox.Checked;
            minimizeToTray = minimizeToTrayCheckBox.Checked;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ClientOptionsFile));
                File.WriteAllLines(ClientOptionsFile, new string[] {
                    notifyGeneral ? "1" : "0", notifyPrivate ? "1" : "0", notifyRequests ? "1" : "0", minimizeToTray ? "1" : "0"
                });
            }
            catch (IOException exception) { ShowStatus(exception.Message); }
            catch (UnauthorizedAccessException exception) { ShowStatus(exception.Message); }
            catch (SecurityException exception) { ShowStatus(exception.Message); }
        }

        private void EnsureTrayIcon()
        {
            if (trayIcon != null) return;
            trayMenu = new ContextMenu();
            trayMenu.MenuItems.Add("Открыть", delegate { RestoreFromTray(); });
            trayMenu.MenuItems.Add("Выйти из приложения", delegate { trayExitRequested = true; Close(); });
            trayIcon = new NotifyIcon();
            trayIcon.Icon = Icon ?? SystemIcons.Application;
            trayIcon.Text = "Tigrulya2000";
            trayIcon.ContextMenu = trayMenu;
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };
            trayIcon.BalloonTipClicked += delegate { OpenNotificationTarget(); };
        }

        private void HideToTray()
        {
            EnsureTrayIcon();
            trayIcon.Visible = true;
            Hide();
        }

        private void RestoreFromTray()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            if (token.Length == 0 && trayIcon != null) trayIcon.Visible = false;
            Activate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Visible && WindowState == FormWindowState.Minimized && minimizeToTray && !String.IsNullOrEmpty(token))
                HideToTray();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel && e.CloseReason == CloseReason.UserClosing && !trayExitRequested &&
                minimizeToTray && token.Length > 0)
            {
                HideToTray();
                e.Cancel = true;
            }
        }

        private bool IsReadingChat(RichTextBox log)
        {
            TabPage page = tabs == null ? null : tabs.SelectedTab;
            return Visible && WindowState != FormWindowState.Minimized && Form.ActiveForm == this &&
                page != null && log != null && page.Contains(log);
        }

        private void ShowMessageNotification(string title, string message, string target, int userId)
        {
            EnsureTrayIcon();
            pendingNotificationTarget = target ?? "";
            pendingNotificationUserId = userId;
            trayIcon.Visible = true;
            trayIcon.ShowBalloonTip(5000, title, message, ToolTipIcon.Info);
        }

        private void OpenNotificationTarget()
        {
            string target = pendingNotificationTarget;
            int userId = pendingNotificationUserId;
            RestoreFromTray();
            if (tabs == null) return;
            if (target == "chat")
                tabs.SelectedIndex = 0;
            else if (target == "pm") OpenPrivateConversation(userId);
            else if (target == "friends") tabs.SelectedIndex = 1;
            pendingNotificationTarget = "";
            pendingNotificationUserId = 0;
        }

        private void OpenPrivateConversation(int userId)
        {
            tabs.SelectedIndex = 2;
            if (userId <= 0 || pmFriendsList == null) return;
            for (int i = 0; i < pmFriendsList.Items.Count; i++)
            {
                FriendItem friend = pmFriendsList.Items[i] as FriendItem;
                if (friend != null && friend.Id == userId)
                {
                    pmFriendsList.SelectedIndex = i;
                    break;
                }
            }
        }

        private string LoadServerUrl()
        {
            try
            {
                if (File.Exists(configFile))
                {
                    string saved = File.ReadAllText(configFile, Encoding.UTF8).Trim();
                    if (saved.Length > 0) return ApiClient.NormalizeUrl(saved);
                }
            }
            catch (IOException exception) { configWarning = "Не удалось прочитать сохранённый адрес сервера: " + exception.Message; }
            catch (UnauthorizedAccessException exception) { configWarning = "Нет доступа к настройке сервера: " + exception.Message; }
            catch (ArgumentException exception) { configWarning = "В настройке сервера указан неверный адрес: " + exception.Message; }
            catch (SecurityException exception) { configWarning = "Windows запретила чтение настройки сервера: " + exception.Message; }
            return "http://localhost:3000";
        }

        private void SaveServerUrl()
        {
            ApiClient.NormalizeUrl(serverBox.Text);
            string directory = Path.GetDirectoryName(configFile);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(configFile, serverBox.Text.Trim().TrimEnd('/'), Encoding.UTF8);
            serverUrl = ApiClient.NormalizeUrl(serverBox.Text);
            configWarning = null;
        }

        private void LoadRememberedCredentials()
        {
            if (!File.Exists(credentialsFile)) return;
            try
            {
                string[] fields = File.ReadAllText(credentialsFile, Encoding.ASCII).Split('\n');
                if (fields.Length != 3 || fields[0].TrimEnd('\r') != "1")
                    throw new FormatException("Файл сохранённого пароля имеет неверный формат.");
                loginNameBox.Text = Encoding.UTF8.GetString(Convert.FromBase64String(fields[1].TrimEnd('\r')));
                loginPasswordBox.Text = UnprotectPassword(fields[2].Trim());
                rememberPasswordCheckBox.Checked = true;
            }
            catch (IOException exception) { SetCredentialLoadWarning(exception.Message); }
            catch (UnauthorizedAccessException exception) { SetCredentialLoadWarning(exception.Message); }
            catch (SecurityException exception) { SetCredentialLoadWarning(exception.Message); }
            catch (FormatException exception) { SetCredentialLoadWarning(exception.Message); }
            catch (CryptographicException exception) { SetCredentialLoadWarning(exception.Message); }
            catch (Win32Exception exception) { SetCredentialLoadWarning(exception.Message); }
            catch (DllNotFoundException exception) { SetCredentialLoadWarning(exception.Message); }
            catch (EntryPointNotFoundException exception) { SetCredentialLoadWarning(exception.Message); }
        }

        private void SetCredentialLoadWarning(string message)
        {
            string warning = "Не удалось загрузить сохранённый пароль: " + message;
            configWarning = String.IsNullOrEmpty(configWarning) ? warning : configWarning + " " + warning;
        }

        private void SaveRememberedCredentials()
        {
            if (!rememberPasswordCheckBox.Checked)
            {
                if (File.Exists(credentialsFile)) File.Delete(credentialsFile);
                return;
            }

            string directory = Path.GetDirectoryName(credentialsFile);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            string username = Convert.ToBase64String(Encoding.UTF8.GetBytes(loginNameBox.Text));
            string encryptedPassword = ProtectPassword(loginPasswordBox.Text);
            File.WriteAllText(credentialsFile, "1\n" + username + "\n" + encryptedPassword, Encoding.ASCII);
        }

        private static string ProtectPassword(string password)
        {
            DataBlob input = CreateDataBlob(Encoding.UTF8.GetBytes(password));
            DataBlob output = new DataBlob();
            try
            {
                if (!CryptProtectData(ref input, "Tigrulya2000", IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, 1, out output))
                    throw new CryptographicException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
                return Convert.ToBase64String(ReadDataBlob(output));
            }
            finally
            {
                if (input.pbData != IntPtr.Zero) Marshal.FreeHGlobal(input.pbData);
                if (output.pbData != IntPtr.Zero) LocalFree(output.pbData);
            }
        }

        private static string UnprotectPassword(string encryptedPassword)
        {
            byte[] encrypted = Convert.FromBase64String(encryptedPassword);
            DataBlob input = CreateDataBlob(encrypted);
            DataBlob output = new DataBlob();
            IntPtr description = IntPtr.Zero;
            try
            {
                if (!CryptUnprotectData(ref input, out description, IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, 1, out output))
                    throw new CryptographicException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
                return Encoding.UTF8.GetString(ReadDataBlob(output));
            }
            finally
            {
                if (input.pbData != IntPtr.Zero) Marshal.FreeHGlobal(input.pbData);
                if (output.pbData != IntPtr.Zero) LocalFree(output.pbData);
                if (description != IntPtr.Zero) LocalFree(description);
            }
        }

        private static DataBlob CreateDataBlob(byte[] data)
        {
            DataBlob blob = new DataBlob();
            blob.cbData = data.Length;
            if (data.Length > 0)
            {
                blob.pbData = Marshal.AllocHGlobal(data.Length);
                Marshal.Copy(data, 0, blob.pbData, data.Length);
            }
            return blob;
        }

        private static byte[] ReadDataBlob(DataBlob blob)
        {
            if (blob.cbData < 0 || (blob.cbData > 0 && blob.pbData == IntPtr.Zero))
                throw new CryptographicException("Windows вернула повреждённые данные пароля.");
            byte[] data = new byte[blob.cbData];
            if (data.Length > 0) Marshal.Copy(blob.pbData, data, 0, data.Length);
            return data;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool CryptProtectData(ref DataBlob dataIn, string description,
            IntPtr optionalEntropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob dataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool CryptUnprotectData(ref DataBlob dataIn, out IntPtr description,
            IntPtr optionalEntropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob dataOut);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        private void BuildLogin()
        {
            registrationMode = false;
            activeTheme = DefaultTheme();
            BackColor = SystemColors.Control;
            workspaceHeader = null;
            logoutButton = null;
            fullScreenButton = null;
            statusTimer.Stop();
            profileUndoVersion++;
            deletedProfilePosts.Clear();
            appStatus = null;
            while (Controls.Count > 0) Controls[0].Dispose();
            if (chatContextMenu != null)
            {
                chatContextMenu.Dispose();
                chatContextMenu = null;
            }
            SetWindowLayout(false);
            loginPanel = new Panel();
            loginPanel.Dock = DockStyle.Fill;
            loginPanel.AutoScroll = true;
            loginPanel.AutoScrollMinSize = new Size(570, 420);
            Controls.Add(loginPanel);
            loginContent = new Panel();
            loginContent.SetBounds(0, 0, 570, 420);
            loginPanel.Controls.Add(loginContent);
            loginPanel.Resize += new EventHandler(LoginPanelResized);

            Label title = new Label();
            title.Text = "Tigrulya2000";
            title.Font = new Font("Tahoma", 18, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(10, 36, 106);
            title.TextAlign = ContentAlignment.MiddleCenter;
            title.SetBounds(20, 8, 530, 36);
            loginContent.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "Настольный чат для Windows 2000 и новее";
            subtitle.ForeColor = SystemColors.GrayText;
            subtitle.TextAlign = ContentAlignment.MiddleCenter;
            subtitle.SetBounds(20, 44, 530, 22);
            loginContent.Controls.Add(subtitle);

            serverGroup = new GroupBox();
            serverGroup.Text = "Подключение к серверу";
            serverGroup.SetBounds(30, 78, 510, 78);
            loginContent.Controls.Add(serverGroup);
            Label serverLabel = new Label();
            serverLabel.Text = "Адрес API:";
            serverLabel.SetBounds(14, 22, 120, 20);
            serverGroup.Controls.Add(serverLabel);
            serverBox = new TextBox();
            serverBox.Text = serverUrl;
            serverBox.SetBounds(14, 42, 350, 22);
            serverGroup.Controls.Add(serverBox);
            Button saveServer = new Button();
            saveServer.Text = "Сохранить адрес";
            saveServer.SetBounds(372, 40, 122, 26);
            saveServer.Click += new EventHandler(SaveServerClicked);
            serverGroup.Controls.Add(saveServer);

            loginGroup = new GroupBox();
            loginGroup.Text = "Вход в аккаунт";
            loginGroup.SetBounds(30, 164, 510, 144);
            loginContent.Controls.Add(loginGroup);
            AddField(loginGroup, "Имя пользователя:", 18, 28, out loginNameBox);
            AddField(loginGroup, "Пароль:", 18, 70, out loginPasswordBox);
            loginPasswordBox.UseSystemPasswordChar = true;
            rememberPasswordCheckBox = new CheckBox();
            rememberPasswordCheckBox.Text = "Сохранить пароль";
            rememberPasswordCheckBox.SetBounds(18, 101, 190, 24);
            loginGroup.Controls.Add(rememberPasswordCheckBox);
            LoadRememberedCredentials();
            Button loginButton = new Button();
            loginButton.Text = "Войти";
            loginButton.SetBounds(400, 98, 88, 26);
            loginButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            loginButton.Click += new EventHandler(LoginClicked);
            loginGroup.Controls.Add(loginButton);

            registerGroup = new GroupBox();
            registerGroup.Text = "Новый аккаунт";
            registerGroup.SetBounds(30, 164, 510, 176);
            registerGroup.Visible = false;
            loginContent.Controls.Add(registerGroup);
            AddField(registerGroup, "Имя пользователя:", 18, 28, out registerNameBox);
            AddField(registerGroup, "Пароль:", 18, 70, out registerPasswordBox);
            AddField(registerGroup, "Повторите пароль:", 18, 112, out registerConfirmBox);
            registerPasswordBox.UseSystemPasswordChar = true;
            registerConfirmBox.UseSystemPasswordChar = true;
            Button registerButton = new Button();
            registerButton.Text = "Регистрация";
            registerButton.SetBounds(378, 140, 110, 26);
            registerButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            registerButton.Click += new EventHandler(RegisterClicked);
            registerGroup.Controls.Add(registerButton);

            authModeButton = new Button();
            authModeButton.Text = "Нет аккаунта? Создать";
            authModeButton.FlatStyle = FlatStyle.Flat;
            authModeButton.ForeColor = Color.FromArgb(0, 51, 153);
            authModeButton.SetBounds(30, 314, 190, 26);
            authModeButton.Click += new EventHandler(AuthModeClicked);
            loginContent.Controls.Add(authModeButton);

            loginMessage = new Label();
            loginMessage.ForeColor = Color.DarkRed;
            loginMessage.SetBounds(30, 346, 510, 34);
            if (!String.IsNullOrEmpty(configWarning))
                loginMessage.Text = configWarning;
            loginContent.Controls.Add(loginMessage);

            loginNote = new Label();
            loginNote.Text = ".NET Framework 2.0 · Win32 controls · настройки сервера сохраняются локально";
            loginNote.ForeColor = SystemColors.GrayText;
            loginNote.TextAlign = ContentAlignment.MiddleCenter;
            loginNote.SetBounds(20, 382, 530, 22);
            loginContent.Controls.Add(loginNote);
            PositionLoginContent();
        }

        private void LoginPanelResized(object sender, EventArgs e)
        {
            PositionLoginContent();
        }

        private void PositionLoginContent()
        {
            if (loginPanel == null || loginContent == null) return;
            Point scroll = loginPanel.AutoScrollPosition;
            int width = loginPanel.ClientSize.Width;
            int height = loginPanel.ClientSize.Height;
            if (loginPanel.HorizontalScroll.Visible) height += SystemInformation.HorizontalScrollBarHeight;
            if (loginPanel.VerticalScroll.Visible) width += SystemInformation.VerticalScrollBarWidth;
            bool needsVertical = loginContent.Height > height ||
                (loginContent.Width > width && loginContent.Height > height - SystemInformation.HorizontalScrollBarHeight);
            if (needsVertical) width -= SystemInformation.VerticalScrollBarWidth;
            if (loginContent.Width > width) height -= SystemInformation.HorizontalScrollBarHeight;
            int x = Math.Max(0, (width - loginContent.Width) / 2);
            int y = Math.Max(0, (height - loginContent.Height) / 2);
            loginContent.Location = new Point(x + scroll.X, y + scroll.Y);
            loginPanel.PerformLayout();
        }

        private void AuthModeClicked(object sender, EventArgs e)
        {
            if (authBusy) return;
            registrationMode = !registrationMode;
            loginGroup.Visible = !registrationMode;
            registerGroup.Visible = registrationMode;
            authModeButton.Text = registrationMode
                ? "Уже есть аккаунт? Войти"
                : "Нет аккаунта? Создать";
            int groupHeight = registrationMode ? 176 : 144;
            int modeButtonY = 164 + groupHeight + 6;
            authModeButton.SetBounds(30, modeButtonY, 190, 26);
            loginMessage.SetBounds(30, modeButtonY + 32, 510, 34);
            loginNote.SetBounds(20, modeButtonY + 68, 530, 22);
            loginContent.Height = modeButtonY + 106;
            loginPanel.AutoScrollMinSize = new Size(loginContent.Width, loginContent.Height);
            PositionLoginContent();
            loginMessage.Text = registrationMode || String.IsNullOrEmpty(configWarning)
                ? "" : configWarning;
            loginMessage.ForeColor = Color.DarkRed;
            if (registrationMode) registerNameBox.Focus();
            else loginNameBox.Focus();
        }

        private static void AddField(Control parent, string label, int x, int y, out TextBox box)
        {
            Label caption = new Label();
            caption.Text = label;
            caption.SetBounds(x, y, 132, 20);
            parent.Controls.Add(caption);
            box = new TextBox();
            box.SetBounds(x + 137, y - 2, Math.Max(170, parent.ClientSize.Width - x - 155), 22);
            parent.Controls.Add(box);
        }

        private void SaveServerClicked(object sender, EventArgs e)
        {
            try
            {
                SaveServerUrl();
                loginMessage.Text = "Адрес сервера сохранён.";
                loginMessage.ForeColor = Color.DarkGreen;
            }
            catch (ArgumentException exception)
            {
                loginMessage.Text = exception.Message;
                loginMessage.ForeColor = Color.DarkRed;
            }
            catch (IOException exception) { ShowLoginError(new ApiResult(exception.Message)); }
            catch (UnauthorizedAccessException exception) { ShowLoginError(new ApiResult(exception.Message)); }
            catch (SecurityException exception) { ShowLoginError(new ApiResult(exception.Message)); }
        }

        private void SetAuthBusy(bool busy)
        {
            authBusy = busy;
            serverGroup.Enabled = !busy;
            loginGroup.Enabled = !busy;
            registerGroup.Enabled = !busy;
            authModeButton.Enabled = !busy;
        }

        private void LoginClicked(object sender, EventArgs e)
        {
            if (authBusy || !PrepareServer()) return;
            SetAuthBusy(true);
            loginMessage.ForeColor = SystemColors.ControlText;
            loginMessage.Text = "Подключение...";
            Dictionary<string, object> body = MakeObject();
            body["username"] = loginNameBox.Text;
            body["password"] = loginPasswordBox.Text;
            RunApi("POST", "/api/login", body, "", delegate(ApiResult result)
            {
                SetAuthBusy(false);
                if (!result.Ok) { ShowLoginError(result); return; }
                string credentialWarning = null;
                try { SaveRememberedCredentials(); }
                catch (IOException exception) { credentialWarning = exception.Message; }
                catch (UnauthorizedAccessException exception) { credentialWarning = exception.Message; }
                catch (SecurityException exception) { credentialWarning = exception.Message; }
                catch (CryptographicException exception) { credentialWarning = exception.Message; }
                catch (Win32Exception exception) { credentialWarning = exception.Message; }
                catch (DllNotFoundException exception) { credentialWarning = exception.Message; }
                catch (EntryPointNotFoundException exception) { credentialWarning = exception.Message; }
                StartSession(result);
                if (credentialWarning != null)
                    MessageBox.Show(this, "Не удалось обновить сохранённый пароль: " + credentialWarning,
                        "Tigrulya2000", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });
        }

        private void RegisterClicked(object sender, EventArgs e)
        {
            if (authBusy || !PrepareServer()) return;
            if (registerPasswordBox.Text != registerConfirmBox.Text)
            {
                loginMessage.Text = "Пароли не совпадают.";
                return;
            }
            Dictionary<string, object> body = MakeObject();
            body["username"] = registerNameBox.Text;
            body["password"] = registerPasswordBox.Text;
            SetAuthBusy(true);
            loginMessage.ForeColor = SystemColors.ControlText;
            loginMessage.Text = "Регистрация...";
            RunApi("POST", "/api/register", body, "", delegate(ApiResult result)
            {
                SetAuthBusy(false);
                if (!result.Ok) { ShowLoginError(result); return; }
                StartSession(result);
            });
        }

        private bool PrepareServer()
        {
            try
            {
                SaveServerUrl();
                return true;
            }
            catch (ArgumentException exception)
            {
                loginMessage.Text = exception.Message;
                loginMessage.ForeColor = Color.DarkRed;
                return false;
            }
            catch (IOException exception) { loginMessage.Text = exception.Message; return false; }
            catch (UnauthorizedAccessException exception) { loginMessage.Text = exception.Message; return false; }
            catch (SecurityException exception) { loginMessage.Text = exception.Message; return false; }
        }

        private void ShowLoginError(ApiResult result)
        {
            loginMessage.ForeColor = Color.DarkRed;
            loginMessage.Text = String.IsNullOrEmpty(result.Error) ? "Не удалось войти." : result.Error;
        }

        private void StartSession(ApiResult result)
        {
            sessionVersion++;
            chatBusy = false;
            chatSendBusy = false;
            pmBusy = false;
            pmSendBusy = false;
            profilePostBusy = false;
            profileAvatarBusy = false;
            shownAvatarPath = "";
            refreshBusy = false;
            token = JsonValue.String(result.Data, "token");
            username = JsonValue.String(result.Data, "username");
            if (token.Length == 0)
            {
                ShowLoginError(new ApiResult("Сервер не вернул токен сессии."));
                return;
            }
            profile = null;
            chatMessages.Clear();
            chatMessageStarts.Clear();
            chatMessageEnds.Clear();
            lastChatId = 0;
            chatLoaded = false;
            lastUnreadPrivate = -1;
            replyTo = null;
            contextChatMessageId = 0;
            pmMessages.Clear();
            pmMessageStarts.Clear();
            pmMessageEnds.Clear();
            lastPmId = 0;
            pmUserId = 0;
            pmReplyTo = null;
            pmUsername = "";
            foundProfile = null;
            foundPin = "";
            BuildWorkspace();
            LoadInitialData();
        }

        private void BuildWorkspace()
        {
            SetWindowLayout(true);
            while (Controls.Count > 0) Controls[0].Dispose();
            workspaceLayout = new TableLayoutPanel();
            workspaceLayout.Dock = DockStyle.Fill;
            workspaceLayout.ColumnCount = 1;
            workspaceLayout.RowCount = 3;
            workspaceLayout.Margin = Padding.Empty;
            workspaceLayout.Padding = Padding.Empty;
            workspaceLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            workspaceLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            workspaceLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            workspaceLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            Controls.Add(workspaceLayout);

            workspaceHeader = new Panel();
            workspaceHeader.Dock = DockStyle.Fill;
            workspaceHeader.Margin = Padding.Empty;
            workspaceHeader.BackColor = Color.FromArgb(10, 36, 106);
            workspaceHeader.Resize += new EventHandler(WorkspaceHeaderResized);
            workspaceLayout.Controls.Add(workspaceHeader, 0, 0);

            brandLabel = new Label();
            brandLabel.Text = "Tigrulya2000";
            brandLabel.ForeColor = Color.White;
            brandLabel.Font = new Font("Tahoma", 10, FontStyle.Bold);
            brandLabel.SetBounds(12, 10, 220, 22);
            workspaceHeader.Controls.Add(brandLabel);

            notificationsLabel = new Label();
            notificationsLabel.Text = "Пользователь: " + username;
            notificationsLabel.ForeColor = Color.White;
            notificationsLabel.TextAlign = ContentAlignment.MiddleRight;
            notificationsLabel.AutoEllipsis = true;
            workspaceHeader.Controls.Add(notificationsLabel);

            logoutButton = new Button();
            logoutButton.Text = "Выход";
            logoutButton.Click += new EventHandler(LogoutClicked);
            workspaceHeader.Controls.Add(logoutButton);
            fullScreenButton = new Button();
            fullScreenButton.Text = "Полный экран";
            fullScreenButton.Click += new EventHandler(FullScreenClicked);
            workspaceHeader.Controls.Add(fullScreenButton);
            LayoutWorkspaceHeader();

            tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Margin = Padding.Empty;
            workspaceLayout.Controls.Add(tabs, 0, 1);
            BuildChatTab();
            BuildFriendsTab();
            BuildPrivateTab();
            BuildProfileTab();
            BuildSettingsTab();

            appStatus = new Label();
            ShowStatus("");
            appStatus.BorderStyle = BorderStyle.Fixed3D;
            appStatus.Dock = DockStyle.Fill;
            appStatus.Margin = Padding.Empty;
            appStatus.AutoEllipsis = true;
            workspaceLayout.Controls.Add(appStatus, 0, 2);
            refreshTimer.Start();
        }

        private void WorkspaceHeaderResized(object sender, EventArgs e)
        {
            LayoutWorkspaceHeader();
        }

        private void LayoutWorkspaceHeader()
        {
            if (workspaceHeader == null || notificationsLabel == null ||
                logoutButton == null || fullScreenButton == null) return;
            int logoutWidth = 72;
            int fullScreenWidth = 110;
            int logoutLeft = Math.Max(240, workspaceHeader.ClientSize.Width - logoutWidth - 12);
            int fullScreenLeft = logoutLeft - fullScreenWidth - 8;
            if (workspaceLayout != null && workspaceLayout.RowStyles.Count > 0)
                workspaceLayout.RowStyles[0].Height = 42;
            int notificationLeft = Math.Min(140, Math.Max(12, fullScreenLeft - 8));
            brandLabel.TextAlign = ContentAlignment.MiddleLeft;
            brandLabel.AutoEllipsis = true;
            brandLabel.SetBounds(12, 10, Math.Max(0, notificationLeft - 20), 22);
            logoutButton.SetBounds(logoutLeft, 7, logoutWidth, 27);
            fullScreenButton.Text = fullScreen ? "Оконный режим" : "Полный экран";
            fullScreenButton.SetBounds(fullScreenLeft, 7, fullScreenWidth, 27);
            notificationsLabel.TextAlign = ContentAlignment.MiddleRight;
            notificationsLabel.SetBounds(notificationLeft, 10, Math.Max(0, fullScreenLeft - notificationLeft - 8), 22);
        }

        private void FullScreenClicked(object sender, EventArgs e)
        {
            ToggleFullScreen();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F11)
            {
                ToggleFullScreen();
                return true;
            }
            if (keyData == Keys.Escape && fullScreen)
            {
                ToggleFullScreen();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ToggleFullScreen()
        {
            if (!fullScreen)
            {
                windowedBounds = Bounds;
                windowedBorderStyle = FormBorderStyle;
                windowedState = WindowState;
                Screen screen = Screen.FromControl(this);
                fullScreen = true;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                Bounds = screen.Bounds;
            }
            else
            {
                fullScreen = false;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = windowedBorderStyle;
                Bounds = windowedBounds;
                WindowState = windowedState;
            }
            LayoutWorkspaceHeader();
        }

        private void SetWindowLayout(bool workspace)
        {
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int minimumWidth = workspace ? 760 : 660;
            int minimumHeight = workspace ? 520 : 520;
            int windowWidth = workspace ? 960 : 700;
            int windowHeight = workspace ? 680 : 560;
            MinimumSize = new Size(Math.Min(minimumWidth, workArea.Width),
                Math.Min(minimumHeight, workArea.Height));
            if (fullScreen)
            {
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                Bounds = Screen.FromControl(this).Bounds;
                return;
            }
            Size = new Size(Math.Min(windowWidth, workArea.Width),
                Math.Min(windowHeight, workArea.Height));
            if (IsHandleCreated)
                Location = new Point(
                    workArea.Left + (workArea.Width - Width) / 2,
                    workArea.Top + (workArea.Height - Height) / 2);
        }

        private TabPage NewTab(string title)
        {
            TabPage page = new TabPage(title);
            page.BackColor = SystemColors.Control;
            page.UseVisualStyleBackColor = false;
            tabs.TabPages.Add(page);
            return page;
        }

        private void BuildChatTab()
        {
            TabPage page = NewTab("Общий чат");
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Margin = Padding.Empty;
            layout.Padding = new Padding(8);
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            page.Controls.Add(layout);

            chatLog = NewChatLog();
            chatLog.Dock = DockStyle.Fill;
            chatLog.Margin = new Padding(0, 0, 0, 6);
            chatLog.MouseUp += new MouseEventHandler(ChatLogMouseUp);
            chatLog.MouseMove += new MouseEventHandler(ChatLogMouseMove);
            chatLog.KeyDown += new KeyEventHandler(ChatLogKeyDown);
            chatLog.KeyUp += new KeyEventHandler(ChatLogKeyUp);
            chatLog.MouseLeave += new EventHandler(ChatLogMouseLeave);
            chatContextMenu = new ContextMenu();
            replyToMessageMenuItem = new MenuItem("Ответить на это сообщение");
            replyToMessageMenuItem.Click += new EventHandler(ReplyToContextMessageClicked);
            copyChatSelectionMenuItem = new MenuItem("Копировать выделенное");
            copyChatSelectionMenuItem.Click += new EventHandler(CopyChatSelectionClicked);
            chatContextMenu.MenuItems.Add(replyToMessageMenuItem);
            chatContextMenu.MenuItems.Add(copyChatSelectionMenuItem);
            chatContextMenu.Popup += new EventHandler(ChatContextMenuPopup);
            chatLog.ContextMenu = chatContextMenu;
            layout.Controls.Add(chatLog, 0, 0);

            TableLayoutPanel replyRow = new TableLayoutPanel();
            replyRow.Dock = DockStyle.Fill;
            replyRow.Margin = new Padding(0, 0, 0, 4);
            replyRow.ColumnCount = 2;
            replyRow.RowCount = 1;
            replyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            replyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
            replyRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(replyRow, 0, 1);

            replyLabel = new Label();
            replyLabel.Text = "Правый щелчок по сообщению — ответ";
            replyLabel.AutoEllipsis = true;
            replyLabel.TextAlign = ContentAlignment.MiddleLeft;
            replyLabel.Dock = DockStyle.Fill;
            replyLabel.Margin = new Padding(0, 0, 6, 0);
            replyRow.Controls.Add(replyLabel, 0, 0);
            Button clear = new Button();
            clear.Text = "Сбросить";
            clear.TextAlign = ContentAlignment.MiddleCenter;
            clear.FlatStyle = FlatStyle.Standard;
            clear.Dock = DockStyle.Fill;
            clear.Margin = Padding.Empty;
            clear.Click += new EventHandler(ClearReplyClicked);
            replyRow.Controls.Add(clear, 1, 0);

            TableLayoutPanel inputRow = new TableLayoutPanel();
            inputRow.Dock = DockStyle.Fill;
            inputRow.Margin = Padding.Empty;
            inputRow.ColumnCount = 2;
            inputRow.RowCount = 1;
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
            inputRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(inputRow, 0, 2);
            chatInput = new TextBox();
            chatInput.MaxLength = 500;
            chatInput.Dock = DockStyle.Fill;
            chatInput.Margin = new Padding(0, 0, 8, 0);
            inputRow.Controls.Add(chatInput, 0, 0);
            Button send = new Button();
            send.Text = "Отправить";
            send.Dock = DockStyle.Fill;
            send.Margin = Padding.Empty;
            send.Click += new EventHandler(SendChatClicked);
            inputRow.Controls.Add(send, 1, 0);
            chatInput.KeyDown += new KeyEventHandler(ChatInputKeyDown);
        }

        private void BuildFriendsTab()
        {
            TabPage page = NewTab("Друзья");
            friendsSearchGroup = new GroupBox();
            friendsSearchGroup.Text = "Найти пользователя";
            page.Controls.Add(friendsSearchGroup);
            pinCaption = new Label();
            pinCaption.Text = "Добавить по PIN (8 цифр)";
            friendsSearchGroup.Controls.Add(pinCaption);
            pinBox = new TextBox();
            pinBox.MaxLength = 8;
            friendsSearchGroup.Controls.Add(pinBox);
            findPinButton = new Button();
            findPinButton.Text = "Найти";
            findPinButton.Click += new EventHandler(SearchPinClicked);
            friendsSearchGroup.Controls.Add(findPinButton);
            searchResult = new Label();
            searchResult.AutoSize = false;
            searchResult.AutoEllipsis = true;
            searchResult.BorderStyle = BorderStyle.FixedSingle;
            friendsSearchGroup.Controls.Add(searchResult);
            searchAction = new Button();
            searchAction.Visible = false;
            searchAction.Click += new EventHandler(SearchActionClicked);
            friendsSearchGroup.Controls.Add(searchAction);

            AddListGroup(page, "Друзья", 0, 0, 100, 100, out friendsList);
            friendsList.DoubleClick += new EventHandler(FriendProfileDoubleClicked);
            friendProfileButton = new Button();
            friendProfileButton.Text = "Профиль";
            friendProfileButton.Click += new EventHandler(FriendProfileDoubleClicked);
            page.Controls.Add(friendProfileButton);
            AddListGroup(page, "Входящие заявки", 0, 0, 100, 100, out incomingList);
            AddListGroup(page, "Исходящие заявки", 0, 0, 100, 100, out outgoingList);

            acceptRequestButton = new Button();
            acceptRequestButton.Text = "Принять";
            acceptRequestButton.Click += new EventHandler(AcceptRequestClicked);
            page.Controls.Add(acceptRequestButton);
            declineRequestButton = new Button();
            declineRequestButton.Text = "Отклонить";
            declineRequestButton.Click += new EventHandler(DeclineRequestClicked);
            page.Controls.Add(declineRequestButton);
            removeFriendButton = new Button();
            removeFriendButton.Text = "Удалить друга";
            removeFriendButton.Click += new EventHandler(RemoveFriendClicked);
            page.Controls.Add(removeFriendButton);
            cancelRequestButton = new Button();
            cancelRequestButton.Text = "Отменить заявку";
            cancelRequestButton.Click += new EventHandler(CancelRequestClicked);
            page.Controls.Add(cancelRequestButton);

            page.AutoScroll = true;
            page.Resize += new EventHandler(FriendsPageResized);
            LayoutFriendsPage(page);
        }

        private void FriendsPageResized(object sender, EventArgs e)
        {
            LayoutFriendsPage((TabPage)sender);
        }

        private void LayoutFriendsPage(TabPage page)
        {
            if (page == null || friendsList == null || incomingList == null || outgoingList == null) return;
            Point scroll = page.AutoScrollPosition;
            int width = Math.Max(320, ScrollPageWidth(page));
            int margin = 8;
            int gap = 8;
            int searchHeight = 164;
            int columnWidth = Math.Max(140, (width - margin * 2 - gap) / 2);
            int listsTop = margin + searchHeight + 8;
            int groupHeight = 206;
            int actionTop = listsTop + groupHeight + 5;
            int outgoingTop = actionTop + 34;
            int outgoingHeight = 148;
            int end = outgoingTop + outgoingHeight + 38;

            page.SuspendLayout();
            friendsSearchGroup.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            friendsSearchGroup.SetBounds(margin + scroll.X, margin + scroll.Y, width - margin * 2, searchHeight);
            pinCaption.SetBounds(12, 20, 190, 18);
            pinBox.SetBounds(12, 42, Math.Min(190, Math.Max(110, width / 3)), 24);
            findPinButton.SetBounds(pinBox.Right + 8, 41, 82, 27);
            searchResult.SetBounds(12, 74, width - margin * 2 - 24, 50);
            searchAction.SetBounds(12, 128, Math.Min(190, width - 48), 25);

            int left = margin;
            int right = margin + columnWidth + gap;
            Control friendsGroup = friendsList.Parent;
            Control incomingGroup = incomingList.Parent;
            friendsGroup.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            incomingGroup.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            friendsGroup.SetBounds(left + scroll.X, listsTop + scroll.Y, columnWidth, groupHeight);
            incomingGroup.SetBounds(right + scroll.X, listsTop + scroll.Y, columnWidth, groupHeight);
            friendsList.SetBounds(10, 22, columnWidth - 22, groupHeight - 32);
            incomingList.SetBounds(10, 22, columnWidth - 22, groupHeight - 32);

            int actionWidth = Math.Max(64, (columnWidth - 8) / 2);
            acceptRequestButton.SetBounds(right + scroll.X, actionTop + scroll.Y, actionWidth, 27);
            declineRequestButton.SetBounds(right + actionWidth + 8 + scroll.X, actionTop + scroll.Y, actionWidth, 27);
            friendProfileButton.SetBounds(left + scroll.X, actionTop + scroll.Y, actionWidth, 27);
            removeFriendButton.SetBounds(left + actionWidth + 8 + scroll.X, actionTop + scroll.Y, actionWidth, 27);
            removeFriendButton.Text = "Удалить";

            Control outgoingGroup = outgoingList.Parent;
            outgoingGroup.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            outgoingGroup.SetBounds(margin + scroll.X, outgoingTop + scroll.Y, width - margin * 2, outgoingHeight);
            outgoingList.SetBounds(10, 22, width - margin * 2 - 22, outgoingHeight - 32);
            cancelRequestButton.SetBounds(margin + scroll.X, outgoingTop + outgoingHeight + 5 + scroll.Y,
                Math.Min(170, width - margin * 2), 27);
            page.AutoScrollMinSize = new Size(width, end + margin);
            page.ResumeLayout();
            page.PerformLayout();
        }

        private void BuildPrivateTab()
        {
            TabPage page = NewTab("Личные сообщения");
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Margin = Padding.Empty;
            layout.Padding = new Padding(8);
            layout.ColumnCount = 2;
            layout.RowCount = 1;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            AddListGroup(page, "Выберите друга", 0, 0, 100, 100, out pmFriendsList);
            Control friendGroup = pmFriendsList.Parent;
            friendGroup.Dock = DockStyle.Fill;
            friendGroup.Margin = new Padding(0, 0, 8, 0);
            layout.Controls.Add(friendGroup, 0, 0);
            pmFriendsList.Dock = DockStyle.Fill;
            pmFriendsList.Margin = new Padding(6, 22, 6, 6);
            pmFriendsList.SelectedIndexChanged += new EventHandler(PmFriendSelected);

            TableLayoutPanel conversation = new TableLayoutPanel();
            conversation.Dock = DockStyle.Fill;
            conversation.Margin = Padding.Empty;
            conversation.ColumnCount = 1;
            conversation.RowCount = 3;
            conversation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            conversation.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            conversation.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            conversation.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.Controls.Add(conversation, 1, 0);

            pmTitle = new Label();
            pmTitle.Text = "Выберите друга слева";
            pmTitle.Font = new Font("Tahoma", 9, FontStyle.Bold);
            pmTitle.AutoEllipsis = true;
            pmTitle.Dock = DockStyle.Fill;
            pmTitle.Margin = new Padding(0, 0, 0, 5);
            conversation.Controls.Add(pmTitle, 0, 0);
            pmLog = NewChatLog();
            pmLog.Dock = DockStyle.Fill;
            pmLog.Margin = new Padding(0, 0, 0, 6);
            pmLog.MouseUp += new MouseEventHandler(ChatLogMouseUp);
            pmLog.MouseMove += new MouseEventHandler(ChatLogMouseMove);
            pmLog.KeyDown += new KeyEventHandler(ChatLogKeyDown);
            pmLog.KeyUp += new KeyEventHandler(ChatLogKeyUp);
            pmLog.MouseLeave += new EventHandler(ChatLogMouseLeave);
            pmLog.ContextMenu = chatContextMenu;
            conversation.Controls.Add(pmLog, 0, 1);

            TableLayoutPanel inputRow = new TableLayoutPanel();
            inputRow.Dock = DockStyle.Fill;
            inputRow.Margin = Padding.Empty;
            inputRow.ColumnCount = 2;
            inputRow.RowCount = 1;
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            inputRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            conversation.Controls.Add(inputRow, 0, 2);
            pmInput = new TextBox();
            pmInput.MaxLength = 500;
            pmInput.Dock = DockStyle.Fill;
            pmInput.Margin = new Padding(0, 0, 8, 0);
            inputRow.Controls.Add(pmInput, 0, 0);
            Button send = new Button();
            send.Text = "Отправить";
            send.Dock = DockStyle.Fill;
            send.Margin = Padding.Empty;
            send.Click += new EventHandler(SendPmClicked);
            inputRow.Controls.Add(send, 1, 0);
            pmInput.KeyDown += new KeyEventHandler(PmInputKeyDown);
        }

        private void BuildProfileTab()
        {
            TabPage page = NewTab("Профиль");
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Margin = Padding.Empty;
            layout.Padding = new Padding(12);
            layout.ColumnCount = 1;
            profileLayout = layout;
            layout.RowCount = 10;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 134));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            page.AutoScroll = true;
            layout.Dock = DockStyle.Top;
            page.Controls.Add(layout);

            profileIdentity = NewSettingsHeading("");
            profileIdentity.Font = new Font(Font.FontFamily, 14, FontStyle.Bold);
            profileIdentity.Dock = DockStyle.Fill;
            profileIdentity.Margin = Padding.Empty;
            TableLayoutPanel header = new TableLayoutPanel();
            header.Dock = DockStyle.Fill;
            header.Margin = Padding.Empty;
            header.ColumnCount = 3;
            header.RowCount = 3;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(header, 0, 0);
            header.Controls.Add(profileIdentity, 1, 0);
            Panel avatarFrame = new Panel();
            avatarFrame.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            avatarFrame.Size = new Size(130, 130);
            avatarFrame.Margin = Padding.Empty;
            avatarFrame.BorderStyle = BorderStyle.FixedSingle;
            header.Controls.Add(avatarFrame, 0, 0);
            header.SetRowSpan(avatarFrame, 3);
            profileAvatar = new PictureBox();
            profileAvatar.Dock = DockStyle.Fill;
            profileAvatar.SizeMode = PictureBoxSizeMode.Zoom;
            profileAvatar.AccessibleName = "Аватар профиля";
            profileAvatar.Disposed += delegate(object sender, EventArgs args)
            {
                PictureBox box = (PictureBox)sender;
                if (box.Image != null) box.Image.Dispose();
            };
            avatarFrame.Controls.Add(profileAvatar);
            profileAvatarPlaceholder = new Label();
            profileAvatarPlaceholder.Text = "?";
            profileAvatarPlaceholder.AccessibleName = "Аватар не установлен";
            profileAvatarPlaceholder.Font = new Font(Font.FontFamily, 35, FontStyle.Bold);
            profileAvatarPlaceholder.BackColor = Color.FromArgb(200, 200, 200);
            profileAvatarPlaceholder.ForeColor = Color.FromArgb(80, 80, 80);
            profileAvatarPlaceholder.TextAlign = ContentAlignment.MiddleCenter;
            profileAvatarPlaceholder.Dock = DockStyle.Fill;
            avatarFrame.Controls.Add(profileAvatarPlaceholder);
            profileAvatarPlaceholder.BringToFront();
            profilePin = NewSettingsHeading("");
            profilePin.Font = profileIdentity.Font;
            profilePin.TextAlign = ContentAlignment.MiddleRight;
            profilePin.Dock = DockStyle.Fill;
            profilePin.Margin = Padding.Empty;
            header.Controls.Add(profilePin, 2, 0);
            FlowLayoutPanel avatarActions = new FlowLayoutPanel();
            avatarActions.Dock = DockStyle.Fill;
            avatarActions.Margin = Padding.Empty;
            avatarActions.WrapContents = false;
            profileAvatarUpload = new Button();
            profileAvatarUpload.Text = "Загрузить фото";
            profileAvatarUpload.Size = new Size(125, 27);
            profileAvatarUpload.Enabled = false;
            profileAvatarUpload.Click += new EventHandler(UploadAvatarClicked);
            avatarActions.Controls.Add(profileAvatarUpload);
            profileAvatarDelete = new Button();
            profileAvatarDelete.Text = "Убрать фото";
            profileAvatarDelete.Size = new Size(110, 27);
            profileAvatarDelete.Enabled = false;
            profileAvatarDelete.Click += new EventHandler(DeleteAvatarClicked);
            avatarActions.Controls.Add(profileAvatarDelete);
            profilePresence = new Label();
            profilePresence.Dock = DockStyle.Fill;
            profilePresence.TextAlign = ContentAlignment.MiddleLeft;
            profilePresence.Font = new Font(Font.FontFamily, 9, FontStyle.Regular);
            header.Controls.Add(profilePresence, 1, 1);
            profileStatusSummary = new Label();
            profileStatusSummary.Dock = DockStyle.Fill;
            profileStatusSummary.TextAlign = ContentAlignment.TopLeft;
            profileStatusSummary.AutoEllipsis = true;
            header.Controls.Add(profileStatusSummary, 1, 2);
            profileBirthSummary = new Label();
            profileBirthSummary.Dock = DockStyle.Fill;
            profileBirthSummary.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(profileBirthSummary, 0, 1);
            Label aboutHeading = NewSettingsHeading("О себе");
            aboutHeading.Name = "profileAboutHeading";
            aboutHeading.Dock = DockStyle.Fill;
            layout.Controls.Add(aboutHeading, 0, 2);
            profileAboutSummary = new Label();
            profileAboutSummary.UseMnemonic = false;
            profileAboutSummary.Dock = DockStyle.Fill;
            profileAboutSummary.Margin = new Padding(3, 3, 3, 4);
            layout.Controls.Add(profileAboutSummary, 0, 3);
            profileEditLink = new LinkLabel();
            profileEditLink.Text = "Редактировать профиль";
            profileEditLink.AutoSize = true;
            profileEditLink.LinkClicked += delegate { SetProfileEditing(!profileEditing); };
            profileEditLink.Visible = false;
            FlowLayoutPanel profileLinks = new FlowLayoutPanel();
            profileLinks.Dock = DockStyle.Fill;
            profileLinks.Margin = Padding.Empty;
            profileLinks.Controls.Add(profileEditLink);
            profilePmLink = new LinkLabel();
            profilePmLink.Text = "Написать в ЛС";
            profilePmLink.AutoSize = true;
            profilePmLink.Visible = false;
            profilePmLink.LinkClicked += delegate { OpenPrivateConversation(profilePmUserId); };
            profileLinks.Controls.Add(profilePmLink);
            layout.Controls.Add(profileLinks, 0, 4);
            profileEditor = new TableLayoutPanel();
            profileEditor.Dock = DockStyle.Fill;
            profileEditor.Margin = Padding.Empty;
            profileEditor.ColumnCount = 1;
            profileEditor.RowCount = 9;
            profileEditor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int[] editorRows = { 34, 20, 27, 20, 27, 20, 63, 27, 34 };
            foreach (int height in editorRows)
                profileEditor.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            profileEditor.Controls.Add(avatarActions, 0, 0);
            layout.Controls.Add(profileEditor, 0, 5);
            profileEditor.Visible = false;
            Label statusLabel = new Label();
            statusLabel.Text = "Статус (до 64 символов):";
            statusLabel.TextAlign = ContentAlignment.BottomLeft;
            statusLabel.Dock = DockStyle.Fill;
            statusLabel.Margin = Padding.Empty;
            profileEditor.Controls.Add(statusLabel, 0, 1);
            profileStatus = new TextBox();
            profileStatus.MaxLength = 64;
            profileStatus.Dock = DockStyle.Fill;
            profileStatus.Margin = new Padding(0, 2, 0, 4);
            profileEditor.Controls.Add(profileStatus, 0, 2);
            Label birthLabel = new Label();
            birthLabel.Text = "Дата рождения (ДД.ММ.ГГГГ, необязательно; видно друзьям):";
            birthLabel.Dock = DockStyle.Fill;
            profileEditor.Controls.Add(birthLabel, 0, 3);
            profileBirthDate = new TextBox();
            profileBirthDate.MaxLength = 10;
            profileBirthDate.Width = 120;
            profileBirthDate.AccessibleName = "Дата рождения (ДД.ММ.ГГГГ)";
            profileEditor.Controls.Add(profileBirthDate, 0, 4);
            Label aboutLabel = new Label();
            aboutLabel.Text = "О себе (до 300 символов):";
            aboutLabel.TextAlign = ContentAlignment.BottomLeft;
            aboutLabel.Dock = DockStyle.Fill;
            aboutLabel.Margin = Padding.Empty;
            profileEditor.Controls.Add(aboutLabel, 0, 5);
            profileAbout = new TextBox();
            profileAbout.Multiline = true;
            profileAbout.MaxLength = 300;
            profileAbout.ScrollBars = ScrollBars.Vertical;
            profileAbout.Dock = DockStyle.Fill;
            profileAbout.Margin = new Padding(0, 2, 0, 6);
            profileEditor.Controls.Add(profileAbout, 0, 6);
            profileShowPin = new CheckBox();
            profileShowPin.Text = "Показывать мой PIN другим пользователям";
            profileShowPin.AutoSize = true;
            profileEditor.Controls.Add(profileShowPin, 0, 7);
            profileSaveButton = new Button();
            profileSaveButton.Text = "Сохранить профиль";
            profileSaveButton.Size = new Size(155, 27);
            profileSaveButton.Click += new EventHandler(SaveProfileClicked);
            profileEditor.Controls.Add(profileSaveButton, 0, 8);
            Label postsLabel = NewSettingsHeading("Посты профиля");
            postsLabel.Dock = DockStyle.Fill;
            postsLabel.Margin = new Padding(0, 2, 0, 2);
            postsLabel.Name = "profilePostsHeading";
            layout.Controls.Add(postsLabel, 0, 6);
            TableLayoutPanel feed = new TableLayoutPanel();
            feed.Dock = DockStyle.Fill;
            feed.Margin = Padding.Empty;
            feed.ColumnCount = 2;
            feed.RowCount = 1;
            feed.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            feed.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            feed.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            profilePosts = new ListBox();
            profilePosts.IntegralHeight = false;
            profilePosts.Dock = DockStyle.Fill;
            profilePosts.SelectedIndexChanged += new EventHandler(ProfilePostSelected);
            ContextMenu postMenu = new ContextMenu();
            postMenu.MenuItems.Add(new MenuItem("Удалить пост", new EventHandler(DeleteProfilePostClicked)));
            profilePostMenu = postMenu;
            profilePosts.Disposed += delegate { postMenu.Dispose(); };
            profilePosts.MouseUp += new MouseEventHandler(ProfilePostsMouseUp);
            feed.Controls.Add(profilePosts, 0, 0);
            profilePostText = new TextBox();
            profilePostText.Multiline = true;
            profilePostText.ReadOnly = true;
            profilePostText.ScrollBars = ScrollBars.Vertical;
            profilePostText.Dock = DockStyle.Fill;
            feed.Controls.Add(profilePostText, 1, 0);
            layout.Controls.Add(feed, 0, 7);
            TableLayoutPanel postRow = new TableLayoutPanel();
            postRow.Dock = DockStyle.Fill;
            postRow.Margin = Padding.Empty;
            postRow.ColumnCount = 2;
            postRow.RowCount = 1;
            postRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            postRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            postRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            profilePostInput = new TextBox();
            profilePostInput.MaxLength = 1000;
            profilePostInput.Multiline = true;
            profilePostInput.ScrollBars = ScrollBars.Vertical;
            profilePostInput.AccessibleName = "Текст нового поста (до 1000 символов)";
            profilePostInput.Dock = DockStyle.Fill;
            postRow.Controls.Add(profilePostInput, 0, 0);
            profilePostButton = new Button();
            profilePostButton.Text = "Опубликовать";
            profilePostButton.Dock = DockStyle.Fill;
            profilePostButton.Click += new EventHandler(PublishProfilePostClicked);
            postRow.Controls.Add(profilePostButton, 1, 0);
            layout.Controls.Add(postRow, 0, 8);
            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.Margin = Padding.Empty;
            actions.WrapContents = false;
            ownProfileButton = new Button();
            ownProfileButton.Text = "К моему профилю";
            ownProfileButton.Size = new Size(145, 27);
            ownProfileButton.Visible = false;
            ownProfileButton.Click += delegate
            {
                profileOpenVersion++;
                if (profile != null) LoadProfileFields();
            };
            actions.Controls.Add(ownProfileButton);
            profilePostRestore = new Button();
            profilePostRestore.Text = "Восстановить пост";
            profilePostRestore.Size = new Size(185, 27);
            profilePostRestore.Visible = false;
            profilePostRestore.Click += new EventHandler(RestoreProfilePostClicked);
            actions.Controls.Add(profilePostRestore);
            tabs.SelectedIndexChanged += delegate(object sender, EventArgs args)
            {
                TabControl control = (TabControl)sender;
                if (!control.Disposing && !control.IsDisposed && control.SelectedTab != page)
                    ClearProfilePostUndo();
            };
            profilePostButton.Enabled = false;
            layout.Controls.Add(actions, 0, 9);
            page.Resize += new EventHandler(ProfilePageResized);
            ProfilePageResized(page, EventArgs.Empty);
        }

        private void ProfilePageResized(object sender, EventArgs e)
        {
            TabPage page = (TabPage)sender;
            if (profilePageResizing) return;
            profilePageResizing = true;
            try
            {
                int scrollbar = SystemInformation.VerticalScrollBarWidth;
                int width = page.Width;
                int minimumHeight = MeasureProfileHeight(width);
                if (minimumHeight > page.Height)
                {
                    width = Math.Max(0, width - scrollbar);
                    minimumHeight = MeasureProfileHeight(width);
                }
                page.SuspendLayout();
                try
                {
                    profileLayout.Height = Math.Max(page.Height, minimumHeight);
                    page.AutoScrollMinSize = new Size(0, minimumHeight);
                }
                finally { page.ResumeLayout(true); }
            }
            finally { profilePageResizing = false; }
        }

        private int MeasureProfileHeight(int width)
        {
            int textWidth = Math.Max(1, width - profileLayout.Padding.Horizontal - profileAboutSummary.Margin.Horizontal);
            int textHeight = profileAboutSummary.GetPreferredSize(new Size(textWidth, 0)).Height;
            profileLayout.RowStyles[3].Height = textHeight + profileAboutSummary.Margin.Vertical;
            int minimumHeight = profileLayout.Padding.Vertical + 100;
            foreach (RowStyle row in profileLayout.RowStyles)
                if (row.SizeType == SizeType.Absolute) minimumHeight += (int)row.Height;
            return minimumHeight;
        }

        private Label NewSettingsHeading(string text)
        {
            Label heading = new Label();
            heading.Text = text;
            heading.Font = new Font(Font, FontStyle.Bold);
            heading.TextAlign = ContentAlignment.MiddleLeft;
            heading.Padding = new Padding(8, 0, 6, 0);
            heading.AutoEllipsis = true;
            ApplySettingsHeadingColors(heading);
            return heading;
        }

        private void ApplySettingsHeadingColors(Label heading)
        {
            Color background = ReadThemeColor("win_title_bg", SystemColors.ActiveCaption);
            Color foreground = ReadThemeColor("win_title_fg", SystemColors.ActiveCaptionText);
            double backgroundLight = ColorLuminance(background);
            double foregroundLight = ColorLuminance(foreground);
            if ((Math.Max(backgroundLight, foregroundLight) + 0.05) /
                (Math.Min(backgroundLight, foregroundLight) + 0.05) < 4.5)
                foreground = backgroundLight > 0.179 ? Color.Black : Color.White;
            heading.BackColor = background;
            heading.ForeColor = foreground;
        }

        private static double ColorLuminance(Color color)
        {
            return 0.2126 * LinearColorChannel(color.R) + 0.7152 * LinearColorChannel(color.G) +
                0.0722 * LinearColorChannel(color.B);
        }

        private static double LinearColorChannel(byte value)
        {
            double channel = value / 255.0;
            return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }

        private void BuildSettingsTab()
        {
            TabPage page = NewTab("Настройки");
            notificationHeading = NewSettingsHeading("Уведомления и фоновый режим");
            page.Controls.Add(notificationHeading);
            themeHeading = NewSettingsHeading("Оформление");
            page.Controls.Add(themeHeading);
            notifyGeneralCheckBox = new CheckBox();
            notifyGeneralCheckBox.Text = "Уведомлять о новых сообщениях в общем чате";
            notifyGeneralCheckBox.SetBounds(16, 40, 420, 24);
            page.Controls.Add(notifyGeneralCheckBox);
            notifyPrivateCheckBox = new CheckBox();
            notifyPrivateCheckBox.Text = "Уведомлять о новых личных сообщениях";
            notifyPrivateCheckBox.SetBounds(16, 68, 420, 24);
            page.Controls.Add(notifyPrivateCheckBox);
            notifyRequestsCheckBox = new CheckBox();
            notifyRequestsCheckBox.Text = "Уведомлять о новых заявках в друзья";
            notifyRequestsCheckBox.SetBounds(16, 96, 420, 24);
            page.Controls.Add(notifyRequestsCheckBox);
            minimizeToTrayCheckBox = new CheckBox();
            minimizeToTrayCheckBox.Text = "Сворачивать приложение в область уведомлений";
            minimizeToTrayCheckBox.SetBounds(16, 124, 420, 24);
            page.Controls.Add(minimizeToTrayCheckBox);
            notifyGeneralCheckBox.Checked = notifyGeneral;
            notifyPrivateCheckBox.Checked = notifyPrivate;
            minimizeToTrayCheckBox.Checked = minimizeToTray;
            notifyRequestsCheckBox.Checked = notifyRequests;
            notifyGeneralCheckBox.CheckedChanged += new EventHandler(ClientOptionChanged);
            notifyPrivateCheckBox.CheckedChanged += new EventHandler(ClientOptionChanged);
            notifyRequestsCheckBox.CheckedChanged += new EventHandler(ClientOptionChanged);
            minimizeToTrayCheckBox.CheckedChanged += new EventHandler(ClientOptionChanged);
            BuildThemeControls(page);
            FillThemeFields(activeTheme);
            page.Resize += new EventHandler(ThemePageResized);
            LayoutThemePage(page);
        }

        private void BuildThemeControls(TabPage page)
        {
            presetLabel = new Label();
            presetLabel.Text = "Готовая палитра:";
            presetLabel.SetBounds(16, 16, 120, 20);
            page.Controls.Add(presetLabel);
            presetBox = new ComboBox();
            presetBox.DropDownStyle = ComboBoxStyle.DropDownList;
            presetBox.Items.AddRange(new object[] {
                "Win98", "Розовая", "Matrix", "Кислотная", "Бардельный", "Frutiger Aero", "Своя палитра"
            });
            presetBox.SetBounds(140, 13, 220, 24);
            presetBox.SelectedIndexChanged += new EventHandler(PresetChanged);
            page.Controls.Add(presetBox);

            for (int i = 0; i < ThemeKeys.Length; i++)
            {
                Label label = new Label();
                label.Text = ThemeLabels[i];
                label.SetBounds(16, 54, 180, 20);
                themeLabels[i] = label;
                page.Controls.Add(label);
                TextBox box = new TextBox();
                box.MaxLength = 7;
                box.SetBounds(16, 76, 100, 22);
                box.TextChanged += new EventHandler(ThemeFieldChanged);
                themeBoxes[i] = box;
                page.Controls.Add(box);
                Panel swatch = new Panel();
                swatch.Name = "swatch_" + i;
                swatch.BorderStyle = BorderStyle.FixedSingle;
                swatch.SetBounds(124, 76, 32, 22);
                themeSwatches[i] = swatch;
                page.Controls.Add(swatch);
            }

            saveThemeButton = new CenteredButton();
            saveThemeButton.Text = "Сохранить на сервере";
            saveThemeButton.TextAlign = ContentAlignment.MiddleCenter;
            saveThemeButton.Click += new EventHandler(SaveThemeClicked);
            page.Controls.Add(saveThemeButton);
            resetThemeButton = new CenteredButton();
            resetThemeButton.Text = "Сбросить";
            resetThemeButton.TextAlign = ContentAlignment.MiddleCenter;
            resetThemeButton.Click += new EventHandler(ResetThemeClicked);
            page.Controls.Add(resetThemeButton);
            generateThemeButton = new CenteredButton();
            generateThemeButton.Text = "Случайная палитра";
            generateThemeButton.TextAlign = ContentAlignment.MiddleCenter;
            generateThemeButton.Click += new EventHandler(GenerateThemeClicked);
            page.Controls.Add(generateThemeButton);
            themeHint = new Label();
            themeHint.Text = "Предпросмотр применяется к этому окну; сохранённая тема привязана к аккаунту.";
            themeHint.AutoSize = false;
            themeHint.AutoEllipsis = true;
            page.Controls.Add(themeHint);
            page.AutoScroll = true;
        }

        private void ThemePageResized(object sender, EventArgs e)
        {
            LayoutThemePage((TabPage)sender);
        }

        private static int ScrollPageWidth(TabPage page)
        {
            return page.ClientSize.Width - (page.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth);
        }

        private void LayoutThemePage(TabPage page)
        {
            if (page == null || themeLabels[ThemeKeys.Length - 1] == null || themeHint == null) return;
            Point scroll = page.AutoScrollPosition;
            int width = Math.Max(280, ScrollPageWidth(page));
            int margin = 16;
            bool twoColumns = width >= 410;
            int columns = twoColumns ? 2 : 1;
            int columnWidth = (width - margin * 2 - (columns - 1) * 20) / columns;
            int rowHeight = 48;
            int rows = twoColumns ? (ThemeKeys.Length + 1) / 2 : ThemeKeys.Length;

            page.SuspendLayout();
            int left = margin + scroll.X;
            int contentWidth = width - margin * 2;
            notificationHeading.SetBounds(left, 12 + scroll.Y, contentWidth, 24);
            notifyGeneralCheckBox.SetBounds(left, 40 + scroll.Y, contentWidth, 24);
            notifyPrivateCheckBox.SetBounds(left, 68 + scroll.Y, contentWidth, 24);
            notifyRequestsCheckBox.SetBounds(left, 96 + scroll.Y, contentWidth, 24);
            minimizeToTrayCheckBox.SetBounds(left, 124 + scroll.Y, contentWidth, 24);
            themeHeading.SetBounds(left, 160 + scroll.Y, contentWidth, 24);
            presetLabel.SetBounds(left, SettingsThemeOffset + 16 + scroll.Y, 120, 20);
            presetBox.SetBounds(140 + scroll.X, SettingsThemeOffset + 13 + scroll.Y, Math.Min(220, Math.Max(120, width - 156)), 24);
            for (int i = 0; i < ThemeKeys.Length; i++)
            {
                int column = twoColumns ? i % 2 : 0;
                int row = twoColumns ? i / 2 : i;
                int x = margin + column * (columnWidth + 20) + scroll.X;
                int y = SettingsThemeOffset + 54 + row * rowHeight + scroll.Y;
                themeLabels[i].SetBounds(x, y, columnWidth - 8, 20);
                themeBoxes[i].SetBounds(x, y + 22, 100, 22);
                themeSwatches[i].SetBounds(x + 108, y + 22, 32, 22);
            }

            int actionsTop = SettingsThemeOffset + 54 + rows * rowHeight + 8 + scroll.Y;
            Button[] buttons = new Button[] { saveThemeButton, resetThemeButton, generateThemeButton };
            int[] widths = new int[] { 156, 90, 142 };
            int availableWidth = width - margin * 2;
            int first = 0;
            while (first < buttons.Length)
            {
                int next = first + 1;
                int rowWidth = widths[first];
                while (next < buttons.Length && rowWidth + 8 + widths[next] <= availableWidth)
                    rowWidth += 8 + widths[next++];
                int x = (width - rowWidth) / 2 + scroll.X;
                for (int i = first; i < next; i++)
                {
                    buttons[i].SetBounds(x, actionsTop, widths[i], 28);
                    x += widths[i] + 8;
                }
                first = next;
                actionsTop += 36;
            }
            themeHint.SetBounds(margin + scroll.X, actionsTop, availableWidth, 40);
            page.AutoScrollMinSize = new Size(width, themeHint.Bottom - scroll.Y + 8);
            page.ResumeLayout();
            page.PerformLayout();
        }

        private void AddListGroup(Control parent, string title, int x, int y, int width, int height, out ListBox list)
        {
            GroupBox group = new GroupBox();
            group.Text = title;
            group.SetBounds(x, y, width, height);
            group.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            parent.Controls.Add(group);
            list = new ListBox();
            list.IntegralHeight = false;
            list.SetBounds(10, 20, width - 22, height - 30);
            list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            group.Controls.Add(list);
        }

        private static RichTextBox NewChatLog()
        {
            RichTextBox log = new RichTextBox();
            log.ReadOnly = true;
            log.WordWrap = true;
            log.DetectUrls = false;
            log.BorderStyle = BorderStyle.Fixed3D;
            log.BackColor = Color.White;
            log.ForeColor = Color.FromArgb(32, 32, 32);
            log.Font = new Font("Tahoma", 9);
            return log;
        }

        private void LoadInitialData()
        {
            RunApi("GET", "/api/me", null, token, delegate(ApiResult result)
            {
                if (!result.Ok) { HandleSessionError(result); return; }
                profile = JsonValue.Object(JsonValue.Get(result.Data, "profile"));
                if (profile == null) { ShowStatus("Сервер вернул профиль в неожиданном формате."); return; }
                username = JsonValue.String(profile, "username");
                notificationsLabel.Text = "Пользователь: " + username;
                LoadProfileFields();
            });
            chatTimer.Start();
            PollChat(null, EventArgs.Empty);
            RunApi("GET", "/api/theme", null, token, delegate(ApiResult result)
            {
                if (!result.Ok) { ShowStatus(result.Error); return; }
                activeTheme = JsonValue.Object(JsonValue.Get(result.Data, "theme"));
                if (activeTheme == null) { ShowStatus("Сервер вернул тему в неожиданном формате."); return; }
                FillThemeFields(activeTheme);
                ApplyTheme(activeTheme);
            });
            RefreshAccountData(null, EventArgs.Empty);
        }

        private void RunApi(string method, string path, object body, string sessionToken, ApiCallback callback)
        {
            RunApi(method, path, body, sessionToken, callback, null, null);
        }

        private void RunApi(string method, string path, object body, string sessionToken,
            ApiCallback callback, byte[] upload, string mediaType)
        {
            string url = serverUrl;
            int requestSessionVersion = sessionVersion;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                ApiResult result = new ApiClient(url, sessionToken).Request(method, path, body, upload, mediaType);
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new MethodInvoker(delegate
                    {
                        if (!IsDisposed && requestSessionVersion == sessionVersion)
                        {
                            if (sessionToken.Length > 0 && path != "/api/logout" && IsAuthError(result))
                                HandleSessionError(result);
                            else
                                callback(result);
                        }
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private void PollChat(object sender, EventArgs e)
        {
            if (chatBusy || token.Length == 0) return;
            chatBusy = true;
            string path = lastChatId == 0 ? "/api/messages" : "/api/messages?since=" + lastChatId;
            RunApi("GET", path, null, token, delegate(ApiResult result)
            {
                chatBusy = false;
                if (result.Ok)
                {
                    ArrayListCompat messages = JsonValue.Array(JsonValue.Get(result.Data, "messages"));
                    if (messages == null) ShowStatus("Сервер вернул список сообщений в неожиданном формате.");
                    else AddChatMessages(messages);
                }
                else if (IsAuthError(result)) HandleSessionError(result);
                else ShowStatus(result.Error);
            });
        }

        private void AddChatMessages(ArrayListCompat messages)
        {
            int firstNewMessage = chatMessages.Count;
            int newIncoming = 0;
            for (int i = 0; i < messages.Count; i++)
            {
                Dictionary<string, object> message = JsonValue.Object(messages[i]);
                if (message == null) continue;
                long id = LongValue(JsonValue.Get(message, "id"));
                if (id <= lastChatId) continue;
                chatMessages.Add(message);
                lastChatId = id;
                if (!String.Equals(JsonValue.String(message, "username"), username, StringComparison.OrdinalIgnoreCase))
                    newIncoming++;
            }
            if (chatLoaded && notifyGeneral && newIncoming > 0 && !IsReadingChat(chatLog))
                ShowMessageNotification("Общий чат", "Новых сообщений: " + newIncoming, "chat", 0);
            chatLoaded = true;
            if (chatMessages.Count > firstNewMessage) RenderChat(firstNewMessage, false);
        }

        private void RenderChat(int firstMessage, bool clear)
        {
            if (chatLog == null) return;
            chatLog.SuspendLayout();
            if (clear)
            {
                chatLog.Clear();
                chatMessageStarts.Clear();
                chatMessageEnds.Clear();
            }
            for (int i = firstMessage; i < chatMessages.Count; i++)
            {
                Dictionary<string, object> message = chatMessages[i];
                chatMessageStarts.Add(chatLog.TextLength);
                string date = JsonValue.String(message, "created_at");
                string time = date.Length >= 16 ? date.Substring(11, 5) : "--:--";
                AppendChatText(chatLog, "[" + time + "] ",
                    IsAeroTheme() ? Color.FromArgb(128, 215, 238) : Color.Gray);
                AppendChatText(chatLog, "<" + JsonValue.String(message, "username") + "> ",
                    ReadThemeColor("chat_user", Color.FromArgb(0, 51, 153)));
                object reply = JsonValue.Get(message, "reply_to");
                AppendChatContent(chatLog, OneLine(JsonValue.String(message, "content")),
                    ReadThemeColor("chat_text", Color.FromArgb(32, 32, 32)));
                if (reply != null)
                {
                    string preview = TrimPreview(OneLine(JsonValue.String(reply, "content")), 64);
                    AppendChatText(chatLog, " (ответ <" + JsonValue.String(reply, "username") + ">: " +
                        preview + ")", IsAeroTheme() ? Color.FromArgb(164, 220, 239) : Color.Gray);
                }
                AppendChatText(chatLog, Environment.NewLine, ReadThemeColor("chat_text", Color.FromArgb(32, 32, 32)));
                chatMessageEnds.Add(chatLog.TextLength);
            }
            chatLog.SelectionStart = chatLog.TextLength;
            chatLog.ScrollToCaret();
            chatLog.ResumeLayout();
        }

        private static void AppendChatText(RichTextBox box, string text, Color color)
        {
            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionColor = color;
            box.AppendText(text);
        }

        private void AppendChatContent(RichTextBox box, string text, Color textColor)
        {
            MatchCollection matches = Regex.Matches(text, @"https?://[^\s<>()]+", RegexOptions.IgnoreCase);
            int position = 0;
            for (int i = 0; i < matches.Count; i++)
            {
                Match match = matches[i];
                int linkLength = match.Length;
                while (linkLength > 0 && ".,!?;:".IndexOf(match.Value[linkLength - 1]) >= 0)
                    linkLength--;
                if (linkLength == 0) continue;

                if (match.Index > position)
                    AppendChatText(box, text.Substring(position, match.Index - position), textColor);

                box.SelectionStart = box.TextLength;
                box.SelectionLength = 0;
                box.SelectionColor = ThemeChatLinkColor();
                box.SelectionFont = new Font(box.Font, FontStyle.Underline);
                box.AppendText(match.Value.Substring(0, linkLength));
                box.SelectionFont = box.Font;

                position = match.Index + linkLength;
                if (linkLength < match.Length)
                {
                    AppendChatText(box, match.Value.Substring(linkLength), textColor);
                    position = match.Index + match.Length;
                }
            }
            if (position < text.Length)
                AppendChatText(box, text.Substring(position), textColor);
        }

        private void ChatLogMouseUp(object sender, MouseEventArgs e)
        {
            RichTextBox log = sender as RichTextBox;
            if (log == null) return;
            if (e.Button == MouseButtons.Left && (Control.ModifierKeys & Keys.Control) != 0)
            {
                string link = LinkAtPosition(log, e.Location);
                if (link != null) OpenChatLink(link);
                return;
            }
            if (e.Button != MouseButtons.Right) return;
            int character = log.GetCharIndexFromPosition(e.Location);
            if (log == chatLog)
            {
                pmReplyTo = null;
                contextChatMessageId = 0;
                for (int i = 0; i < chatMessageStarts.Count; i++)
                    if (character >= chatMessageStarts[i] && character < chatMessageEnds[i])
                    { contextChatMessageId = LongValue(JsonValue.Get(chatMessages[i], "id")); return; }
            }
            else if (log == pmLog)
            {
                contextChatMessageId = 0;
                pmReplyTo = null;
                for (int i = 0; i < pmMessageStarts.Count; i++)
                    if (character >= pmMessageStarts[i] && character < pmMessageEnds[i])
                    { contextChatMessageId = LongValue(JsonValue.Get(pmMessages[i], "id")); pmReplyTo = pmMessages[i]; return; }
            }
        }

        private void ChatLogMouseMove(object sender, MouseEventArgs e)
        {
            RichTextBox log = sender as RichTextBox;
            if (log != null) UpdateChatCursor(log, e.Location);
        }

        private void ChatLogKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.ControlKey)
            {
                RichTextBox log = sender as RichTextBox;
                if (log != null) UpdateChatCursor(log, log.PointToClient(Cursor.Position));
            }
        }

        private void ChatLogKeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.ControlKey)
            {
                RichTextBox log = sender as RichTextBox;
                if (log != null) UpdateChatCursor(log, log.PointToClient(Cursor.Position));
            }
        }

        private void ChatLogMouseLeave(object sender, EventArgs e)
        {
            RichTextBox log = sender as RichTextBox;
            if (log != null) RestoreChatTextCursor(log);
        }

        private void UpdateChatCursor(RichTextBox log, Point location)
        {
            bool controlPressed = (Control.ModifierKeys & Keys.Control) != 0;
            bool isLink = LinkAtPosition(log, location) != null;
            if (controlPressed && isLink)
                log.Cursor = Cursors.Hand;
            else
                RestoreChatTextCursor(log);
        }

        private static void RestoreChatTextCursor(RichTextBox log)
        {
            if (log.Cursor == Cursors.Hand) log.Cursor = Cursors.IBeam;
        }

        private void ChatContextMenuPopup(object sender, EventArgs e)
        {
            bool privateMessage = pmLog != null && pmLog.Focused;
            replyToMessageMenuItem.Enabled = privateMessage ? pmReplyTo != null :
                FindChatMessage(contextChatMessageId) != null;
            copyChatSelectionMenuItem.Enabled = (privateMessage ? pmLog : chatLog).SelectionLength > 0;
        }

        private void ReplyToContextMessageClicked(object sender, EventArgs e)
        {
            if (pmLog != null && pmLog.Focused && pmReplyTo != null)
            {
                pmInput.Text = "";
                pmTitle.Text = "Ответ на <" + JsonValue.String(pmReplyTo, "from_username") + ">: " +
                    TrimPreview(OneLine(JsonValue.String(pmReplyTo, "content")), 68);
                pmInput.Focus();
                return;
            }
            replyTo = FindChatMessage(contextChatMessageId);
            if (replyTo == null) return;
            replyLabel.Text = "Ответ на <" + JsonValue.String(replyTo, "username") + ">: " +
                TrimPreview(OneLine(JsonValue.String(replyTo, "content")), 68);
            chatInput.Focus();
        }

        private void CopyChatSelectionClicked(object sender, EventArgs e)
        {
            RichTextBox log = chatContextMenu.SourceControl as RichTextBox;
            if (log != null && log.SelectionLength > 0) log.Copy();
        }

        private static string LinkAtPosition(RichTextBox log, Point location)
        {
            int character = log.GetCharIndexFromPosition(location);
            MatchCollection matches = Regex.Matches(log.Text, @"https?://[^\s<>()]+", RegexOptions.IgnoreCase);
            for (int i = 0; i < matches.Count; i++)
            {
                Match match = matches[i];
                int linkLength = match.Length;
                while (linkLength > 0 && ".,!?;:".IndexOf(match.Value[linkLength - 1]) >= 0)
                    linkLength--;
                if (character >= match.Index && character < match.Index + linkLength)
                    return match.Value.Substring(0, linkLength);
            }
            return null;
        }

        private void OpenChatLink(string address)
        {
            Uri link;
            if (!Uri.TryCreate(address, UriKind.Absolute, out link) ||
                (link.Scheme != Uri.UriSchemeHttp && link.Scheme != Uri.UriSchemeHttps))
            {
                ShowStatus("Можно открывать только ссылки HTTP и HTTPS.");
                return;
            }

            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo(link.AbsoluteUri);
                startInfo.UseShellExecute = true;
                Process.Start(startInfo);
            }
            catch (Win32Exception exception) { ShowStatus("Не удалось открыть ссылку: " + exception.Message); }
            catch (InvalidOperationException exception) { ShowStatus("Не удалось открыть ссылку: " + exception.Message); }
            catch (SecurityException exception) { ShowStatus("Windows запретила открыть ссылку: " + exception.Message); }
        }

        private Dictionary<string, object> FindChatMessage(long id)
        {
            for (int i = 0; i < chatMessages.Count; i++)
                if (LongValue(JsonValue.Get(chatMessages[i], "id")) == id) return chatMessages[i];
            return null;
        }

        private void ClearReplyClicked(object sender, EventArgs e)
        {
            replyTo = null;
            replyLabel.Text = "Правый щелчок по сообщению — ответ";
        }

        private void ChatInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                SendChatClicked(sender, EventArgs.Empty);
            }
        }

        private void SendChatClicked(object sender, EventArgs e)
        {
            if (chatSendBusy) return;
            string content = chatInput.Text.Trim();
            if (content.Length == 0) { ShowStatus("Введите сообщение."); return; }
            chatSendBusy = true;
            chatInput.Enabled = false;
            Dictionary<string, object> body = MakeObject();
            body["content"] = content;
            if (replyTo != null) body["reply_to_id"] = LongValue(JsonValue.Get(replyTo, "id"));
            RunApi("POST", "/api/messages", body, token, delegate(ApiResult result)
            {
                chatSendBusy = false;
                chatInput.Enabled = true;
                if (!result.Ok) { ShowStatus(result.Error); return; }
                chatInput.Clear();
                replyTo = null;
                replyLabel.Text = "Правый щелчок по сообщению — ответ";
                PollChat(null, EventArgs.Empty);
                chatInput.Focus();
            });
        }

        private void RefreshAccountData(object sender, EventArgs e)
        {
            if (refreshBusy || token.Length == 0) return;
            refreshBusy = true;
            RunApi("GET", "/api/friends", null, token, delegate(ApiResult friendsResult)
            {
                if (friendsResult.Ok)
                {
                    ArrayListCompat friends = JsonValue.Array(JsonValue.Get(friendsResult.Data, "friends"));
                    if (friends == null) ShowStatus("Сервер вернул список друзей в неожиданном формате.");
                    else FillFriends(friends);
                }
                else if (IsAuthError(friendsResult)) HandleSessionError(friendsResult);
                else ShowStatus(friendsResult.Error);
                RunApi("GET", "/api/friend-requests", null, token, delegate(ApiResult requestsResult)
                {
                    if (requestsResult.Ok)
                    {
                        ArrayListCompat incoming = JsonValue.Array(JsonValue.Get(requestsResult.Data, "incoming"));
                        ArrayListCompat outgoing = JsonValue.Array(JsonValue.Get(requestsResult.Data, "outgoing"));
                        if (incoming == null || outgoing == null)
                            ShowStatus("Сервер вернул заявки в неожиданном формате.");
                        else
                        {
                            FillRequests(incomingList, incoming);
                            FillRequests(outgoingList, outgoing);
                        }
                    }
                    else if (IsAuthError(requestsResult)) HandleSessionError(requestsResult);
                    else ShowStatus(requestsResult.Error);
                    RunApi("GET", "/api/notifications", null, token, delegate(ApiResult notificationResult)
                    {
                        refreshBusy = false;
                        if (notificationResult.Ok)
                        {
                            notificationsLabel.Text = username + " · заявки: " +
                                JsonValue.String(notificationResult.Data, "incoming_requests") +
                                " · непрочитанные ЛС: " + JsonValue.String(notificationResult.Data, "unread_pm");
                            int unread;
                            if (Int32.TryParse(JsonValue.String(notificationResult.Data, "unread_pm"), out unread) && unread >= 0)
                            {
                                if (notifyPrivate && lastUnreadPrivate >= 0 && unread > lastUnreadPrivate)
                                {
                                    string fromUsername = JsonValue.String(notificationResult.Data, "unread_pm_from_username");
                                    int senderId = JsonValue.Int(notificationResult.Data, "unread_pm_from_user_id");
                                    string text = fromUsername.Length == 0 ? "Новое личное сообщение" :
                                        "Новое сообщение от " + fromUsername;
                                    ShowMessageNotification("Личные сообщения", text, "pm", senderId);
                                }
                                lastUnreadPrivate = unread;
                            }
                            int requests;
                            if (Int32.TryParse(JsonValue.String(notificationResult.Data, "incoming_requests"), out requests) && requests >= 0)
                            {
                                if (notifyRequests && lastIncomingRequests >= 0 && requests > lastIncomingRequests)
                                    ShowMessageNotification("Заявки в друзья", "Новых заявок: " + (requests - lastIncomingRequests), "friends", 0);
                                lastIncomingRequests = requests;
                            }
                        }
                        else if (IsAuthError(notificationResult)) HandleSessionError(notificationResult);
                        else ShowStatus(notificationResult.Error);
                    });
                });
            });
        }

        private int FindUnreadFriendId()
        {
            if (pmUserId > 0) return pmUserId;
            return 0;
        }

        private void FillFriends(ArrayListCompat values)
        {
            int oldSelectedId = SelectedFriendId(pmFriendsList);
            int oldFriendId = SelectedFriendId(friendsList);
            updatingFriends = true;
            friendsList.BeginUpdate();
            pmFriendsList.BeginUpdate();
            friendsList.Items.Clear();
            pmFriendsList.Items.Clear();
            for (int i = 0; i < values.Count; i++)
            {
                Dictionary<string, object> data = JsonValue.Object(values[i]);
                if (data == null) continue;
                FriendItem friend = new FriendItem(data);
                friendsList.Items.Add(friend);
                pmFriendsList.Items.Add(friend);
                if (friend.Id == oldFriendId) friendsList.SelectedItem = friend;
                if (friend.Id == oldSelectedId) pmFriendsList.SelectedItem = friend;
            }
            friendsList.EndUpdate();
            pmFriendsList.EndUpdate();
            updatingFriends = false;
            if (oldSelectedId != SelectedFriendId(pmFriendsList))
                PmFriendSelected(pmFriendsList, EventArgs.Empty);
        }

        private void FillRequests(ListBox list, ArrayListCompat values)
        {
            if (list == null) return;
            list.Items.Clear();
            for (int i = 0; i < values.Count; i++)
            {
                Dictionary<string, object> data = JsonValue.Object(values[i]);
                if (data != null) list.Items.Add(new RequestItem(data));
            }
        }

        private void SearchPinClicked(object sender, EventArgs e)
        {
            int searchVersion = ++pinSearchVersion;
            foundProfile = null;
            searchAction.Visible = false;
            string pin = Regex.Replace(pinBox.Text, "[^0-9]", "");
            if (pin.Length != 8) { searchResult.Text = "Введите PIN из 8 цифр."; return; }
            foundPin = pin;
            searchResult.Text = "Поиск...";
            RunApi("GET", "/api/profile/pin/" + pin, null, token, delegate(ApiResult result)
            {
                if (searchVersion != pinSearchVersion) return;
                if (!result.Ok)
                {
                    foundProfile = null;
                    searchResult.Text = result.Error;
                    return;
                }
                foundProfile = JsonValue.Object(JsonValue.Get(result.Data, "profile"));
                if (foundProfile == null) { searchResult.Text = "Сервер вернул профиль в неожиданном формате."; return; }
                DisplayFoundProfile();
            });
        }

        private void DisplayFoundProfile()
        {
            if (foundProfile == null) return;
            string visiblePin = JsonValue.String(foundProfile, "pin");
            searchResult.Text = JsonValue.String(foundProfile, "username") +
                " · PIN " + (visiblePin.Length > 0 ? visiblePin : "********") +
                Environment.NewLine + "Статус: " + JsonValue.String(foundProfile, "status") +
                Environment.NewLine + "Онлайн: " + (JsonValue.Bool(foundProfile, "online") ? "да" : "нет") +
                Environment.NewLine + JsonValue.String(foundProfile, "about");
            if (JsonValue.Bool(foundProfile, "is_self"))
            {
                searchAction.Visible = false;
                return;
            }
            searchAction.Visible = true;
            if (JsonValue.Bool(foundProfile, "is_friend")) searchAction.Text = "Удалить из друзей";
            else if (JsonValue.Bool(foundProfile, "request_received")) searchAction.Text = "Принять заявку";
            else if (JsonValue.Bool(foundProfile, "request_sent")) searchAction.Text = "Отменить заявку";
            else searchAction.Text = "Отправить заявку";
        }

        private void SearchActionClicked(object sender, EventArgs e)
        {
            if (foundProfile == null) return;
            string path = "/api/friends";
            string method = "POST";
            Dictionary<string, object> body = MakeObject();
            body["pin"] = foundPin;
            if (JsonValue.Bool(foundProfile, "is_friend"))
            {
                method = "DELETE";
                path += "/" + JsonValue.String(foundProfile, "id");
                body = null;
            }
            else if (JsonValue.Bool(foundProfile, "request_received"))
            {
                path = "/api/friend-requests/" + JsonValue.String(foundProfile, "request_id") + "/accept";
                body = MakeObject();
            }
            else if (JsonValue.Bool(foundProfile, "request_sent"))
            {
                CancelOutgoingRequest(JsonValue.Int(foundProfile, "id"));
                return;
            }
            RunApi(method, path, body, token, delegate(ApiResult result)
            {
                if (!result.Ok) { ShowStatus(result.Error); return; }
                SearchPinClicked(null, EventArgs.Empty);
                RefreshAccountData(null, EventArgs.Empty);
            });
        }

        private void AcceptRequestClicked(object sender, EventArgs e)
        {
            RequestItem item = incomingList.SelectedItem as RequestItem;
            if (item != null) CompleteRequest(item.Id, true);
        }

        private void DeclineRequestClicked(object sender, EventArgs e)
        {
            RequestItem item = incomingList.SelectedItem as RequestItem;
            if (item != null) CompleteRequest(item.Id, false);
        }

        private void CancelRequestClicked(object sender, EventArgs e)
        {
            RequestItem item = outgoingList.SelectedItem as RequestItem;
            if (item != null) CompleteRequest(item.Id, false);
        }

        private void CompleteRequest(int requestId, bool accept)
        {
            string suffix = accept ? "/accept" : "/decline";
            RunApi("POST", "/api/friend-requests/" + requestId + suffix, MakeObject(), token, delegate(ApiResult result)
            {
                if (!result.Ok) ShowStatus(result.Error);
                else RefreshAccountData(null, EventArgs.Empty);
            });
        }

        private void CancelOutgoingRequest(int friendId)
        {
            RunApi("GET", "/api/friend-requests", null, token, delegate(ApiResult result)
            {
                if (!result.Ok) { ShowStatus(result.Error); return; }
                ArrayListCompat values = JsonValue.Array(JsonValue.Get(result.Data, "outgoing"));
                if (values == null) { ShowStatus("Сервер вернул список заявок в неожиданном формате."); return; }
                for (int i = 0; i < values.Count; i++)
                {
                    Dictionary<string, object> item = JsonValue.Object(values[i]);
                    if (item != null && JsonValue.Int(item, "user_id") == friendId)
                    {
                        CompleteRequest(JsonValue.Int(item, "id"), false);
                        return;
                    }
                }
                ShowStatus("Исходящая заявка не найдена.");
            });
        }

        private void RemoveFriendClicked(object sender, EventArgs e)
        {
            FriendItem friend = friendsList.SelectedItem as FriendItem;
            if (friend == null) { ShowStatus("Выберите друга."); return; }
            if (MessageBox.Show(this, "Удалить " + friend.Name + " из друзей?", "Друзья",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            RunApi("DELETE", "/api/friends/" + friend.Id, null, token, delegate(ApiResult result)
            {
                if (!result.Ok) ShowStatus(result.Error);
                else RefreshAccountData(null, EventArgs.Empty);
            });
        }

        private void PmFriendSelected(object sender, EventArgs e)
        {
            if (updatingFriends) return;
            FriendItem selected = pmFriendsList.SelectedItem as FriendItem;
            pmReplyTo = null;
            if (selected == null)
            {
                pmUserId = 0;
                pmUsername = "";
                pmMessages.Clear();
                pmMessageStarts.Clear();
                pmMessageEnds.Clear();
                lastPmId = 0;
                pmTitle.Text = "Выберите друга слева";
                pmLog.Clear();
                pmTimer.Stop();
                return;
            }
            pmUserId = selected.Id;
            pmUsername = selected.Name;
            pmTitle.Text = "Личные сообщения: " + pmUsername;
            pmMessages.Clear();
            pmMessageStarts.Clear();
            pmMessageEnds.Clear();
            lastPmId = 0;
            pmLog.Clear();
            pmTimer.Stop();
            LoadPrivateMessages(true);
            pmTimer.Start();
        }

        private void PollPrivateMessages(object sender, EventArgs e)
        {
            if (!pmBusy && pmUserId > 0 && IsReadingChat(pmLog)) LoadPrivateMessages(false);
        }

        private void LoadPrivateMessages(bool replace)
        {
            if (pmBusy || pmUserId <= 0) return;
            pmBusy = true;
            int selectedUser = pmUserId;
            string path = "/api/pm/" + selectedUser;
            if (!replace && lastPmId > 0) path += "?since=" + lastPmId;
            RunApi("GET", path, null, token, delegate(ApiResult result)
            {
                pmBusy = false;
                if (selectedUser != pmUserId)
                {
                    if (pmUserId > 0) LoadPrivateMessages(true);
                    return;
                }
                if (!result.Ok) { ShowStatus(result.Error); return; }
                ArrayListCompat messages = JsonValue.Array(JsonValue.Get(result.Data, "messages"));
                if (messages == null) { ShowStatus("Сервер вернул список личных сообщений в неожиданном формате."); return; }
                if (replace)
                {
                    pmMessages.Clear();
                    pmMessageStarts.Clear();
                    pmMessageEnds.Clear();
                    lastPmId = 0;
                }
                int firstNewMessage = pmMessages.Count;
                for (int i = 0; i < messages.Count; i++)
                {
                    Dictionary<string, object> message = JsonValue.Object(messages[i]);
                    if (message == null) continue;
                    long id = LongValue(JsonValue.Get(message, "id"));
                    if (id <= lastPmId) continue;
                    pmMessages.Add(message);
                    lastPmId = id;
                }
                if (replace || pmMessages.Count > firstNewMessage)
                    RenderPrivateMessages(firstNewMessage, replace);
            });
        }

        private void RenderPrivateMessages(int firstMessage, bool clear)
        {
            if (clear)
            {
                pmLog.Clear();
                pmMessageStarts.Clear();
                pmMessageEnds.Clear();
            }
            for (int i = firstMessage; i < pmMessages.Count; i++)
            {
                Dictionary<string, object> message = pmMessages[i];
                pmMessageStarts.Add(pmLog.TextLength);
                string date = JsonValue.String(message, "created_at");
                string time = date.Length >= 16 ? date.Substring(11, 5) : "--:--";
                bool mine = JsonValue.Int(message, "from_user_id") == JsonValue.Int(profile, "id");
                AppendChatText(pmLog, "[" + time + "] ",
                    IsAeroTheme() ? Color.FromArgb(128, 215, 238) : Color.Gray);
                AppendChatText(pmLog, mine ? "<Я> " : "<" + JsonValue.String(message, "from_username") + "> ",
                    mine ? Color.FromArgb(0, 51, 153) : ReadThemeColor("chat_user", Color.FromArgb(0, 51, 153)));
                AppendChatContent(pmLog, OneLine(JsonValue.String(message, "content")),
                    ReadThemeColor("chat_text", Color.FromArgb(32, 32, 32)));
                object reply = JsonValue.Get(message, "reply_to");
                if (reply != null)
                    AppendChatText(pmLog, " (ответ <" + JsonValue.String(reply, "username") + ">: " +
                        TrimPreview(OneLine(JsonValue.String(reply, "content")), 64) + ")",
                        IsAeroTheme() ? Color.FromArgb(164, 220, 239) : Color.Gray);
                AppendChatText(pmLog, Environment.NewLine,
                    ReadThemeColor("chat_text", Color.FromArgb(32, 32, 32)));
                pmMessageEnds.Add(pmLog.TextLength);
            }
            pmLog.SelectionStart = pmLog.TextLength;
            pmLog.ScrollToCaret();
        }

        private void PmInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                SendPmClicked(sender, EventArgs.Empty);
            }
        }

        private void SendPmClicked(object sender, EventArgs e)
        {
            if (pmSendBusy) return;
            if (pmUserId <= 0) { ShowStatus("Сначала выберите друга."); return; }
            string content = pmInput.Text.Trim();
            if (content.Length == 0) { ShowStatus("Введите сообщение."); return; }
            int recipientId = pmUserId;
            pmSendBusy = true;
            pmInput.Enabled = false;
            Dictionary<string, object> body = MakeObject();
            body["to_user_id"] = recipientId;
            body["content"] = content;
            if (pmReplyTo != null) body["reply_to_id"] = LongValue(JsonValue.Get(pmReplyTo, "id"));
            RunApi("POST", "/api/pm", body, token, delegate(ApiResult result)
            {
                pmSendBusy = false;
                pmInput.Enabled = true;
                if (!result.Ok) { ShowStatus(result.Error); return; }
                if (pmUserId == recipientId)
                {
                    pmInput.Clear();
                    pmReplyTo = null;
                    pmTitle.Text = "Личные сообщения: " + pmUsername;
                    LoadPrivateMessages(false);
                    pmInput.Focus();
                }
            });
        }

        private void ShowAvatar(string path)
        {
            if (!ApiClient.IsAvatarPath(path)) path = "";
            UpdateAvatarActions(path);
            if (path == shownAvatarPath && profileAvatar.Image != null) return;
            shownAvatarPath = path;
            int version = ++avatarImageVersion;
            SetAvatarImage(null);
            if (path.Length == 0 || !IsHandleCreated) return;
            string url = serverUrl;
            int currentSession = sessionVersion;
            ThreadPool.QueueUserWorkItem(delegate
            {
                byte[] bytes = new ApiClient(url, "").DownloadAvatar(path);
                if (bytes == null || IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new MethodInvoker(delegate
                    {
                        if (IsDisposed || currentSession != sessionVersion || version != avatarImageVersion) return;
                        try
                        {
                            using (MemoryStream stream = new MemoryStream(bytes, false))
                            using (Image image = Image.FromStream(stream, false, true))
                            {
                                if (image.RawFormat.Guid == ImageFormat.Jpeg.Guid && image.Width == 128 && image.Height == 128)
                                    SetAvatarImage(new Bitmap(image));
                            }
                        }
                        catch (ArgumentException) { }
                        catch (System.Runtime.InteropServices.ExternalException) { }
                        catch (OutOfMemoryException) { }
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private void SetAvatarImage(Image image)
        {
            Image previous = profileAvatar.Image;
            profileAvatar.Image = image;
            if (previous != null) previous.Dispose();
            profileAvatarPlaceholder.Visible = image == null;
        }

        private void UpdateAvatarActions(string path)
        {
            profileAvatarUpload.Text = ApiClient.IsAvatarPath(path) ? "Заменить фото" : "Загрузить фото";
            profileAvatarUpload.Enabled = !viewingFriendProfile && !profileAvatarBusy && profile != null;
            profileAvatarDelete.Enabled = profileAvatarUpload.Enabled && ApiClient.IsAvatarPath(path);
        }

        private void UploadAvatarClicked(object sender, EventArgs e)
        {
            if (viewingFriendProfile || profileAvatarBusy || profile == null) return;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Загрузить аватар (до 2 МБ)";
                dialog.Filter = "Изображения JPEG и PNG|*.jpg;*.jpeg;*.png";
                dialog.RestoreDirectory = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    byte[] bytes;
                    using (FileStream stream = File.OpenRead(dialog.FileName))
                    {
                        if (stream.Length == 0 || stream.Length > ApiClient.MaxAvatarUploadBytes)
                        {
                            ShowStatus("Размер файла должен быть от 1 байта до 2 МБ.");
                            return;
                        }
                        bytes = new byte[(int)stream.Length];
                        int offset = 0;
                        while (offset < bytes.Length)
                        {
                            int count = stream.Read(bytes, offset, bytes.Length - offset);
                            if (count == 0) throw new IOException("Файл изменился при чтении.");
                            offset += count;
                        }
                    }
                    string mediaType;
                    if (bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255)
                        mediaType = "image/jpeg";
                    else if (bytes.Length >= 8 && bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71 &&
                        bytes[4] == 13 && bytes[5] == 10 && bytes[6] == 26 && bytes[7] == 10)
                        mediaType = "image/png";
                    else { ShowStatus("Выберите изображение JPEG или PNG."); return; }
                    ChangeAvatar("PUT", bytes, mediaType);
                }
                catch (IOException exception) { ShowStatus(exception.Message); }
                catch (UnauthorizedAccessException exception) { ShowStatus(exception.Message); }
                catch (SecurityException exception) { ShowStatus(exception.Message); }
            }
        }

        private void DeleteAvatarClicked(object sender, EventArgs e)
        {
            if (viewingFriendProfile || profileAvatarBusy || profile == null) return;
            if (MessageBox.Show(this, "Убрать фото профиля?", "Аватар", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                ChangeAvatar("DELETE", null, null);
        }

        private void ChangeAvatar(string method, byte[] upload, string mediaType)
        {
            profileAvatarBusy = true;
            UpdateAvatarActions(shownAvatarPath);
            RunApi(method, "/api/profile/avatar", null, token, delegate(ApiResult result)
            {
                profileAvatarBusy = false;
                if (!result.Ok)
                {
                    UpdateAvatarActions(shownAvatarPath);
                    ShowStatus(result.Error);
                    return;
                }
                string path = JsonValue.String(result.Data, "avatar_url");
                if (profile != null) profile["avatar_url"] = path;
                if (!viewingFriendProfile) ShowAvatar(path);
                ShowStatus(method == "PUT" ? "Фото профиля обновлено." : "Фото профиля удалено.");
            }, upload, mediaType);
        }

        private void LoadProfileFields()
        {
            ShowProfilePage(profile, true);
        }

        private void ShowProfilePage(Dictionary<string, object> data, bool own)
        {
            int version = ++profileViewVersion;
            viewingFriendProfile = !own;
            ClearProfilePostUndo();
            RenderProfileSummary(data, own);
            profileEditLink.Visible = own;
            profilePmUserId = !own && JsonValue.Bool(data, "is_friend") ? JsonValue.Int(data, "id") : 0;
            profilePmLink.Visible = profilePmUserId > 0;
            ShowAvatar(JsonValue.String(data, "avatar_url"));
            profileLayout.RowStyles[4].Height = own || profilePmUserId > 0 ? 24 : 0;
            profileLayout.RowStyles[8].Height = own ? 58 : 0;
            profileLayout.RowStyles[9].Height = own && deletedProfilePosts.Count == 0 ? 0 : 34;
            ((TabPage)profileLayout.Parent).AutoScrollPosition = Point.Empty;
            SetProfileEditing(false);
            ownProfileButton.Visible = !own;
            profilePostInput.Parent.Visible = own;
            UpdateProfilePostActions();
            LoadProfilePosts(JsonValue.Int(data, "id"), version);
        }

        private void SetProfileEditing(bool open)
        {
            open = open && !viewingFriendProfile && profile != null;
            if (open && !profileEditing)
            {
                profileStatus.Text = JsonValue.String(profile, "status");
                profileAbout.Text = WindowsNewlines(JsonValue.String(profile, "about"));
                profileBirthDate.Text = JsonValue.String(profile, "birth_date");
                profileShowPin.Checked = ShouldShowProfilePin(profile);
            }
            profileEditing = open;
            profileEditor.Visible = open;
            profileEditLink.Text = open ? "Скрыть редактирование" : "Редактировать профиль";
            int editorHeight = 0;
            if (open)
                foreach (RowStyle row in profileEditor.RowStyles) editorHeight += (int)row.Height;
            profileLayout.RowStyles[5].Height = editorHeight;
            TabPage page = (TabPage)profileLayout.Parent;
            ProfilePageResized(page, EventArgs.Empty);
        }

        private static readonly string[] ProfileBirthMonths = {
            "января", "февраля", "марта", "апреля", "мая", "июня", "июля", "августа", "сентября", "октября", "ноября", "декабря"
        };
        private static readonly string[] ProfileActivityMonths = {
            "янв.", "февр.", "марта", "апр.", "мая", "июня", "июля", "авг.", "сент.", "окт.", "нояб.", "дек."
        };

        private static bool ShouldShowProfilePin(Dictionary<string, object> data)
        {
            return JsonValue.Bool(data, "show_pin");
        }

        private void RenderProfileSummary(Dictionary<string, object> data, bool own)
        {
            profileIdentity.Text = JsonValue.String(data, "username");
            string pin = JsonValue.String(data, "pin");
            bool showPin = pin.Length > 0;
            profilePin.Text = showPin ? "PIN: " + pin : "";
            profilePin.Visible = showPin;
            ((TableLayoutPanel)profilePin.Parent).ColumnStyles[2].Width = showPin ? profilePin.PreferredWidth + 4 : 0;
            bool showDetails = own || JsonValue.Bool(data, "is_friend");
            DateTime birth;
            string date = DateTime.TryParseExact(JsonValue.String(data, "birth_date"), "dd.MM.yyyy",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out birth)
                ? birth.Day + " " + ProfileBirthMonths[birth.Month - 1] + " " + birth.ToString("yyyy", System.Globalization.CultureInfo.InvariantCulture)
                : "(не указан)";
            profileBirthSummary.Text = showDetails ? "Дата рождения: " + date : "";
            profileLayout.RowStyles[1].Height = showDetails ? 22 : 0;
            profilePresence.Text = showDetails ? (JsonValue.Bool(data, "online") ? "В сети" :
                FormatProfilePresence(JsonValue.String(data, "last_seen_at"), DateTime.Now)) : "";
            string status = JsonValue.String(data, "status");
            profileStatusSummary.Text = "Статус: " + (status.Length == 0 ? "Не указан" : status);
            string about = JsonValue.String(data, "about");
            profileAboutSummary.Text = about.Length == 0 ? "Пока ничего не написано." : WindowsNewlines(about);
        }

        private static string FormatProfilePresence(string value, DateTime now)
        {
            DateTime seen;
            if (!DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                out seen)) return "";
            seen = seen.ToLocalTime();
            string time = seen.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            if (seen.Date == now.Date) return "Был в " + time;
            if (seen.Date == now.Date.AddDays(-1)) return "Был вчера в " + time;
            return "Был " + seen.Day + " " + ProfileActivityMonths[seen.Month - 1] +
                (seen.Year == now.Year ? "" : " " + seen.Year) + " в " + time;
        }

        private void FriendProfileDoubleClicked(object sender, EventArgs e)
        {
            FriendItem friend = friendsList == null ? null : friendsList.SelectedItem as FriendItem;
            if (friend == null) return;
            int version = ++profileOpenVersion;
            RunApi("GET", "/api/profile/user/" + friend.Id, null, token, delegate(ApiResult result)
            {
                if (version != profileOpenVersion) return;
                if (!result.Ok) { ShowStatus(result.Error); return; }
                Dictionary<string, object> friendProfile = JsonValue.Object(JsonValue.Get(result.Data, "profile"));
                if (friendProfile == null) { ShowStatus("Сервер вернул профиль в неожиданном формате."); return; }
                ShowProfilePage(friendProfile, false);
                tabs.SelectedIndex = 3;
            });
        }

        private void LoadProfilePosts(int userId, int version)
        {
            profilePosts.Items.Clear();
            profilePostText.Text = "Загрузка постов…";
            if (userId <= 0) { profilePostText.Text = "Профиль не найден."; return; }
            RunApi("GET", "/api/profile/user/" + userId + "/posts", null, token, delegate(ApiResult result)
            {
                if (version != profileViewVersion) return;
                ArrayListCompat posts = result.Ok ? JsonValue.Array(JsonValue.Get(result.Data, "posts")) : null;
                if (posts == null)
                {
                    profilePostText.Text = "Не удалось загрузить посты.";
                    return;
                }
                profilePosts.BeginUpdate();
                for (int i = 0; i < posts.Count; i++)
                {
                    ProfilePostItem item = new ProfilePostItem(posts[i]);
                    if (item.Id > 0) profilePosts.Items.Add(item);
                }
                profilePosts.EndUpdate();
                if (profilePosts.Items.Count > 0) profilePosts.SelectedIndex = 0;
                else profilePostText.Text = "Постов пока нет.";
            });
        }

        private void ProfilePostSelected(object sender, EventArgs e)
        {
            ProfilePostItem item = profilePosts.SelectedItem as ProfilePostItem;
            profilePostText.Text = item == null ? "" : item.Date + Environment.NewLine + Environment.NewLine + WindowsNewlines(item.Content);
            UpdateProfilePostActions();
        }

        private void UpdateProfilePostActions()
        {
            profilePostButton.Enabled = !viewingFriendProfile && !profilePostBusy && profile != null;
            profilePostInput.ReadOnly = profilePostBusy;
            profilePostRestore.Enabled = !profilePostBusy;
        }

        private void ProfilePostsMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || viewingFriendProfile || profilePostBusy || profile == null) return;
            int index = profilePosts.IndexFromPoint(e.Location);
            if (index == ListBox.NoMatches || !profilePosts.GetItemRectangle(index).Contains(e.Location) ||
                !(profilePosts.Items[index] is ProfilePostItem)) return;
            profilePosts.SelectedIndex = index;
            profilePostMenu.Show(profilePosts, e.Location);
        }

        private void PublishProfilePostClicked(object sender, EventArgs e)
        {
            if (viewingFriendProfile || profilePostBusy || profile == null) return;
            string content = profilePostInput.Text.Trim();
            if (content.Length == 0 || content.Length > 1000)
            {
                ShowStatus("Введите текст поста (от 1 до 1000 символов).");
                return;
            }
            Dictionary<string, object> body = MakeObject();
            body["content"] = content;
            ChangeProfilePosts("POST", "/api/profile/posts", body);
        }

        private void DeleteProfilePostClicked(object sender, EventArgs e)
        {
            ProfilePostItem item = profilePosts.SelectedItem as ProfilePostItem;
            if (viewingFriendProfile || profilePostBusy || item == null) return;
            if (MessageBox.Show(this, "Удалить выбранный пост?", "Посты профиля", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            ChangeProfilePosts("DELETE", "/api/profile/posts/" + item.Id + "?undo=1", null);
        }

        private void RestoreProfilePostClicked(object sender, EventArgs e)
        {
            if (viewingFriendProfile || profilePostBusy || deletedProfilePosts.Count == 0) return;
            Dictionary<string, object> body = MakeObject();
            body["undo_token"] = deletedProfilePosts.Peek();
            ChangeProfilePosts("POST", "/api/profile/posts/restore", body);
        }

        private void ClearProfilePostUndo()
        {
            profileUndoVersion++;
            if (deletedProfilePosts.Count == 0) return;
            deletedProfilePosts.Clear();
            UpdateProfilePostUndo();
        }

        private void UpdateProfilePostUndo()
        {
            int count = deletedProfilePosts.Count;
            profilePostRestore.Visible = !viewingFriendProfile && count > 0;
            profilePostRestore.Text = count > 1 ? "Восстановить пост (" + count + ")" : "Восстановить пост";
            profileLayout.RowStyles[9].Height = viewingFriendProfile || count > 0 ? 34 : 0;
            ProfilePageResized(profileLayout.Parent, EventArgs.Empty);
        }

        private void ChangeProfilePosts(string method, string path, object body)
        {
            int undoVersion = profileUndoVersion;
            bool restore = path == "/api/profile/posts/restore";
            bool delete = method == "DELETE";
            profilePostBusy = true;
            UpdateProfilePostActions();
            RunApi(method, path, body, token, delegate(ApiResult result)
            {
                profilePostBusy = false;
                bool sameVisit = undoVersion == profileUndoVersion && !viewingFriendProfile;
                if (sameVisit && delete && result.Ok)
                {
                    string undoToken = JsonValue.String(result.Data, "undo_token");
                    if (undoToken.Length > 0) deletedProfilePosts.Push(undoToken);
                }
                if (sameVisit && restore && deletedProfilePosts.Count > 0 &&
                    (result.Ok || result.StatusCode == 404 || result.StatusCode == 410))
                    deletedProfilePosts.Pop();
                UpdateProfilePostUndo();
                UpdateProfilePostActions();
                if (!result.Ok) { ShowStatus(result.Error); return; }
                if (!delete && !restore) profilePostInput.Clear();
                if (!viewingFriendProfile)
                    LoadProfilePosts(JsonValue.Int(profile, "id"), ++profileViewVersion);
                ShowStatus(restore ? "Пост восстановлен." : (delete ? "Пост удалён." : "Пост опубликован."), true);
            });
        }

        private static string WindowsNewlines(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", Environment.NewLine);
        }

        private void SaveProfileClicked(object sender, EventArgs e)
        {
            if (viewingFriendProfile || !profileEditing || !profileSaveButton.Enabled) return;
            Dictionary<string, object> body = MakeObject();
            body["status"] = profileStatus.Text;
            body["about"] = profileAbout.Text;
            body["show_pin"] = profileShowPin.Checked;
            string birth = profileBirthDate.Text.Trim();
            if (birth != JsonValue.String(profile, "birth_date")) body["birth_date"] = birth;
            profileSaveButton.Enabled = false;
            RunApi("PUT", "/api/profile", body, token, delegate(ApiResult result)
            {
                profileSaveButton.Enabled = true;
                if (!result.Ok) { ShowStatus(result.Error); return; }
                Dictionary<string, object> updated = JsonValue.Object(JsonValue.Get(result.Data, "profile"));
                if (updated == null) { ShowStatus("Сервер не вернул обновлённый профиль."); return; }
                updated["avatar_url"] = JsonValue.String(profile, "avatar_url");
                profile = updated;
                if (!viewingFriendProfile)
                {
                    RenderProfileSummary(profile, true);
                    SetProfileEditing(false);
                }
                ShowStatus("Профиль сохранён.");
            });
        }

        private void PresetChanged(object sender, EventArgs e)
        {
            int index = presetBox.SelectedIndex;
            if (selectingPreset || index < 0 || index >= PresetCount) return;
            Dictionary<string, object> theme = Preset(index);
            FillThemeFields(theme);
            ApplyTheme(theme);
        }

        private void ThemeFieldChanged(object sender, EventArgs e)
        {
            if (themeBoxes[0] == null) return;
            Dictionary<string, object> theme;
            if (selectingPreset) return;
            if (TryReadTheme(out theme))
            {
                UpdatePresetSelection(theme);
                ApplyTheme(theme);
            }
            else UpdatePresetSelection(null);
        }

        private bool TryReadTheme(out Dictionary<string, object> theme)
        {
            theme = MakeObject();
            for (int i = 0; i < ThemeKeys.Length; i++)
            {
                string value = themeBoxes[i].Text.Trim();
                if (!Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$")) return false;
                theme[ThemeKeys[i]] = value.ToLowerInvariant();
            }
            return true;
        }

        private void FillThemeFields(Dictionary<string, object> theme)
        {
            selectingPreset = true;
            try
            {
                for (int i = 0; i < ThemeKeys.Length; i++)
                    themeBoxes[i].Text = JsonValue.String(theme, ThemeKeys[i]);
            }
            finally { selectingPreset = false; }
            UpdatePresetSelection(theme);
        }

        private void UpdatePresetSelection(Dictionary<string, object> theme)
        {
            int selection = PresetCount;
            if (theme != null)
            {
                for (int index = 0; index < PresetCount; index++)
                {
                    Dictionary<string, object> preset = Preset(index);
                    int i = 0;
                    while (i < ThemeKeys.Length && String.Equals(JsonValue.String(theme, ThemeKeys[i]),
                        JsonValue.String(preset, ThemeKeys[i]), StringComparison.OrdinalIgnoreCase)) i++;
                    if (i == ThemeKeys.Length) { selection = index; break; }
                }
            }
            selectingPreset = true;
            try { presetBox.SelectedIndex = selection; }
            finally { selectingPreset = false; }
        }

        private void SaveThemeClicked(object sender, EventArgs e)
        {
            Dictionary<string, object> theme;
            if (!TryReadTheme(out theme)) { ShowStatus("Цвета должны иметь формат #RRGGBB."); return; }
            RunApi("PUT", "/api/theme", theme, token, delegate(ApiResult result)
            {
                if (!result.Ok) { ShowStatus(result.Error); return; }
                activeTheme = JsonValue.Object(JsonValue.Get(result.Data, "theme"));
                if (activeTheme == null) { ShowStatus("Сервер не вернул сохранённую тему."); return; }
                FillThemeFields(activeTheme);
                ApplyTheme(activeTheme);
                ShowStatus("Тема сохранена в аккаунте.");
            });
        }

        private void ResetThemeClicked(object sender, EventArgs e)
        {
            RunApi("POST", "/api/theme/reset", MakeObject(), token, delegate(ApiResult result)
            {
                if (!result.Ok) { ShowStatus(result.Error); return; }
                activeTheme = JsonValue.Object(JsonValue.Get(result.Data, "theme"));
                if (activeTheme == null) { ShowStatus("Сервер не вернул сброшенную тему."); return; }
                FillThemeFields(activeTheme);
                ApplyTheme(activeTheme);
                ShowStatus("Установлена классическая тема.");
            });
        }

        private void GenerateThemeClicked(object sender, EventArgs e)
        {
            Dictionary<string, object> theme = MakeObject();
            for (int i = 0; i < ThemeKeys.Length; i++)
                theme[ThemeKeys[i]] = String.Format("#{0:X6}", random.Next(0x1000000)).ToLowerInvariant();
            FillThemeFields(theme);
            ApplyTheme(theme);
        }

        private void ApplyTheme(Dictionary<string, object> theme)
        {
            activeTheme = theme;
            BackColor = ReadThemeColor("body_bg", SystemColors.Control);
            if (tabs == null) return;
            tabs.BackColor = ReadThemeColor("body_bg", SystemColors.Control);
            foreach (TabPage page in tabs.TabPages) page.BackColor = ReadThemeColor("body_bg", SystemColors.Control);
            ApplyThemeToControls(this);
            LayoutWorkspaceHeader();
            if (chatLog != null)
            {
                chatLog.BackColor = IsAeroTheme()
                    ? Color.FromArgb(0, 71, 106)
                    : ReadThemeColor("chat_bg", Color.White);
                chatLog.ForeColor = ReadThemeColor("chat_text", Color.FromArgb(32, 32, 32));
                chatLog.Font = IsAeroTheme()
                    ? new Font("Courier New", 9)
                    : new Font("Tahoma", 9);
                RenderChat(0, true);
            }
            if (pmLog != null)
            {
                pmLog.BackColor = IsAeroTheme()
                    ? Color.FromArgb(0, 71, 106)
                    : ReadThemeColor("chat_bg", Color.White);
                pmLog.ForeColor = ReadThemeColor("chat_text", Color.FromArgb(32, 32, 32));
                pmLog.Font = IsAeroTheme()
                    ? new Font("Courier New", 9)
                    : new Font("Tahoma", 9);
                RenderPrivateMessages(0, true);
            }
            for (int i = 0; i < themeBoxes.Length; i++)
            {
                Control[] controls = tabs.Controls.Find("swatch_" + i, true);
                if (controls.Length > 0)
                    controls[0].BackColor = ReadThemeColor(ThemeKeys[i], SystemColors.Control);
            }
        }

        private void ApplyThemeToControls(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                child.Paint -= new PaintEventHandler(PaintAeroBackground);
                Color[] headerGradient;
                bool paintHeaderGradient = child == workspaceHeader &&
                    TryGetHeaderGradient(out headerGradient);
                if (paintHeaderGradient)
                    child.Paint += new PaintEventHandler(PaintAeroBackground);
                if (child is TabControl || child is TabPage)
                {
                    if (child is TabPage) child.BackColor = ReadThemeColor("body_bg", SystemColors.Control);
                    ApplyThemeToControls(child);
                    continue;
                }
                if (child == notificationHeading || child == themeHeading || child == profileIdentity ||
                    child == profilePin || child.Name == "profilePostsHeading" || child.Name == "profileAboutHeading")
                {
                    ApplySettingsHeadingColors((Label)child);
                    continue;
                }
                if (child == profileAvatarPlaceholder) continue;
                if (child == profileEditLink || child == profilePmLink)
                {
                    LinkLabel link = (LinkLabel)child;
                    link.LinkColor = ThemeLabelForeColor();
                    link.ActiveLinkColor = link.LinkColor;
                    link.LinkBehavior = LinkBehavior.AlwaysUnderline;
                }
                bool inputControl = child is TextBox || child is ListBox || child is ComboBox;
                child.BackColor = inputControl
                    ? ThemeInputBackColor()
                    : ReadThemeColor("panel_bg", SystemColors.Control);
                if (inputControl) child.ForeColor = ThemeInputForeColor();
                if (child is Label || child is GroupBox || child is CheckBox)
                    child.ForeColor = ThemeLabelForeColor();
                if (child is Button)
                {
                    child.BackColor = ReadThemeColor("nav_bg", SystemColors.Control);
                    child.ForeColor = ThemeButtonForeColor();
                }
                if (child.HasChildren) ApplyThemeToControls(child);
            }
            if (notificationsLabel != null && notificationsLabel.Parent != null)
            {
                notificationsLabel.Parent.BackColor = ReadThemeColor("header_bg", Color.Navy);
                notificationsLabel.ForeColor = ReadThemeColor("header_subtitle", Color.White);
                if (brandLabel != null)
                    brandLabel.ForeColor = ReadThemeColor("header_title", Color.White);
                notificationsLabel.BackColor = Color.Transparent;
                if (brandLabel != null) brandLabel.BackColor = Color.Transparent;
                if (IsAeroTheme())
                {
                    logoutButton.BackColor = Color.FromArgb(0, 83, 158);
                    logoutButton.ForeColor = Color.White;
                    logoutButton.FlatStyle = FlatStyle.Popup;
                }
                else
                {
                    logoutButton.FlatStyle = FlatStyle.Standard;
                }
            }
        }

        private bool IsAeroTheme()
        {
            return ReadThemeColor("header_bg", Color.Empty) == Color.FromArgb(0, 50, 219) &&
                ReadThemeColor("body_bg", Color.Empty) == Color.FromArgb(189, 234, 242) &&
                ReadThemeColor("user_badge_bg", Color.Empty) == Color.FromArgb(59, 141, 36);
        }

        private bool IsMatrixTheme()
        {
            return ReadThemeColor("header_bg", Color.Empty) == Color.FromArgb(0, 17, 0) &&
                ReadThemeColor("body_bg", Color.Empty) == Color.FromArgb(10, 10, 10) &&
                ReadThemeColor("user_badge_bg", Color.Empty) == Color.FromArgb(0, 51, 0);
        }

        private bool IsBordelloTheme()
        {
            return ReadThemeColor("header_bg", Color.Empty) == Color.FromArgb(92, 0, 17) &&
                ReadThemeColor("body_bg", Color.Empty) == Color.FromArgb(139, 69, 87) &&
                ReadThemeColor("user_badge_bg", Color.Empty) == Color.FromArgb(114, 47, 55);
        }

        private Color ThemeInputBackColor()
        {
            if (IsMatrixTheme()) return Color.FromArgb(12, 18, 12);
            if (IsBordelloTheme()) return Color.FromArgb(58, 24, 33);
            if (IsAeroTheme()) return Color.FromArgb(222, 244, 238);
            if (ReadThemeColor("body_bg", Color.Empty) == Color.FromArgb(255, 192, 203))
                return Color.FromArgb(255, 239, 245);
            if (ReadThemeColor("body_bg", Color.Empty) == Color.FromArgb(204, 204, 255))
                return Color.FromArgb(242, 240, 255);
            return Color.White;
        }

        private Color ThemeInputForeColor()
        {
            if (IsMatrixTheme()) return Color.FromArgb(0, 255, 0);
            if (IsBordelloTheme()) return Color.FromArgb(255, 228, 220);
            if (IsAeroTheme()) return Color.FromArgb(0, 59, 67);
            if (ReadThemeColor("body_bg", Color.Empty) == Color.FromArgb(255, 192, 203))
                return Color.FromArgb(74, 0, 40);
            if (ReadThemeColor("body_bg", Color.Empty) == Color.FromArgb(204, 204, 255))
                return Color.FromArgb(34, 0, 68);
            return Color.Black;
        }

        private Color ThemeLabelForeColor()
        {
            if (IsMatrixTheme()) return Color.FromArgb(0, 255, 0);
            if (IsBordelloTheme()) return Color.FromArgb(74, 0, 16);
            return ReadThemeColor("win_title_bg", Color.Navy);
        }

        private Color ThemeButtonForeColor()
        {
            if (IsBordelloTheme()) return Color.FromArgb(255, 215, 0);
            return ReadThemeColor("link_color", Color.Navy);
        }

        private Color ThemeChatLinkColor()
        {
            if (IsMatrixTheme()) return Color.FromArgb(0, 255, 0);
            if (IsBordelloTheme()) return Color.FromArgb(255, 215, 0);
            if (IsAeroTheme()) return Color.FromArgb(180, 255, 100);
            Color body = ReadThemeColor("body_bg", Color.Empty);
            if (body == Color.FromArgb(255, 192, 203)) return Color.FromArgb(255, 105, 180);
            if (body == Color.FromArgb(204, 204, 255)) return Color.FromArgb(255, 0, 255);
            return ReadThemeColor("link_color", Color.Navy);
        }

        private bool TryGetHeaderGradient(out Color[] colors)
        {
            Color header = ReadThemeColor("header_bg", Color.Empty);
            Color body = ReadThemeColor("body_bg", Color.Empty);
            Color badge = ReadThemeColor("user_badge_bg", Color.Empty);
            if (IsAeroTheme())
            {
                colors = new Color[] {
                    Color.FromArgb(114, 221, 255),
                    Color.FromArgb(23, 101, 232),
                    Color.FromArgb(0, 50, 219)
                };
                return true;
            }
            if (header == Color.FromArgb(255, 105, 180) &&
                body == Color.FromArgb(255, 192, 203) &&
                badge == Color.FromArgb(199, 21, 133))
            {
                colors = new Color[] {
                    Color.FromArgb(255, 154, 208),
                    Color.FromArgb(255, 105, 180),
                    Color.FromArgb(199, 21, 133)
                };
                return true;
            }
            if (header == Color.FromArgb(102, 0, 204) &&
                body == Color.FromArgb(204, 204, 255) &&
                badge == Color.FromArgb(102, 0, 204))
            {
                colors = new Color[] {
                    Color.FromArgb(187, 102, 255),
                    Color.FromArgb(153, 0, 255),
                    Color.FromArgb(102, 0, 204)
                };
                return true;
            }
            if (header == Color.FromArgb(92, 0, 17) &&
                body == Color.FromArgb(139, 69, 87) &&
                badge == Color.FromArgb(114, 47, 55))
            {
                colors = new Color[] {
                    Color.FromArgb(155, 48, 75),
                    Color.FromArgb(114, 32, 51),
                    Color.FromArgb(74, 0, 16)
                };
                return true;
            }
            colors = null;
            return false;
        }

        private void PaintAeroBackground(object sender, PaintEventArgs e)
        {
            Control control = (Control)sender;
            if (control != workspaceHeader) return;
            Rectangle bounds = control.ClientRectangle;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            Color[] colors;
            if (!TryGetHeaderGradient(out colors)) return;
            float[] positions = new float[] { 0f, 0.48f, 1f };

            using (LinearGradientBrush brush = new LinearGradientBrush(bounds,
                colors[0], colors[colors.Length - 1], LinearGradientMode.Vertical))
            {
                ColorBlend blend = new ColorBlend(colors.Length);
                blend.Colors = colors;
                blend.Positions = positions;
                brush.InterpolationColors = blend;
                e.Graphics.FillRectangle(brush, bounds);
            }
        }

        private Color ReadThemeColor(string key, Color fallback)
        {
            string value = JsonValue.String(activeTheme, key);
            if (Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$"))
            {
                try { return ColorTranslator.FromHtml(value); }
                catch (ArgumentException) { }
            }
            return fallback;
        }

        private void LogoutClicked(object sender, EventArgs e)
        {
            string oldToken = token;
            if (oldToken.Length == 0) return;
            sessionVersion++;
            chatBusy = false;
            chatSendBusy = false;
            pmBusy = false;
            pmSendBusy = false;
            profilePostBusy = false;
            profileAvatarBusy = false;
            shownAvatarPath = "";
            refreshBusy = false;
            token = "";
            chatTimer.Stop();
            pmTimer.Stop();
            refreshTimer.Stop();
            RunApi("POST", "/api/logout", MakeObject(), oldToken, delegate(ApiResult result)
            {
                if (!result.Ok && !IsAuthError(result) && !authBusy)
                    ShowLoginError(new ApiResult("Вы вышли в клиенте, но сервер не подтвердил выход: " + result.Error));
            });
            username = "";
            profile = null;
            BuildLogin();
            if (loginMessage.Text.Length == 0) loginMessage.Text = "Вы вышли из аккаунта.";
        }

        private void HandleSessionError(ApiResult result)
        {
            if (IsAuthError(result))
            {
                sessionVersion++;
                chatBusy = false;
                chatSendBusy = false;
                pmBusy = false;
                pmSendBusy = false;
                token = "";
                chatTimer.Stop();
                pmTimer.Stop();
                refreshTimer.Stop();
                refreshBusy = false;
                chatBusy = false;
                chatSendBusy = false;
                pmBusy = false;
                pmSendBusy = false;
                BuildLogin();
                ShowLoginError(new ApiResult("Сессия завершена. Войдите снова."));
            }
            else ShowStatus(result.Error);
        }

        private static bool IsAuthError(ApiResult result)
        {
            return result != null && result.StatusCode == 401;
        }

        private void ShowStatus(string message)
        {
            ShowStatus(message, false);
        }

        private void ShowStatus(string message, bool temporary)
        {
            statusTimer.Stop();
            if (appStatus != null)
            {
                appStatus.Text = String.IsNullOrEmpty(message) ? "Подключено к " + serverUrl : message;
                if (temporary) statusTimer.Start();
            }
            else if (loginMessage != null) loginMessage.Text = message;
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
                trayMenu.Dispose();
            }
            chatTimer.Stop();
            pmTimer.Stop();
            refreshTimer.Stop();
            if (token.Length > 0)
            {
                string endingToken = token;
                ThreadPool.QueueUserWorkItem(delegate { new ApiClient(serverUrl, endingToken).Request("POST", "/api/logout", MakeObject()); });
            }
        }

        private static Dictionary<string, object> MakeObject()
        {
            return new Dictionary<string, object>();
        }

        private static long LongValue(object value)
        {
            long result;
            return Int64.TryParse(Convert.ToString(value), out result) ? result : 0;
        }

        private static string TrimPreview(string value, int length)
        {
            if (value == null) return "";
            return value.Length <= length ? value : value.Substring(0, length - 3) + "...";
        }

        private static string OneLine(string value)
        {
            if (value == null) return "";
            return value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        }

        private static int SelectedFriendId(ListBox list)
        {
            FriendItem item = list == null ? null : list.SelectedItem as FriendItem;
            return item == null ? 0 : item.Id;
        }

        private static Dictionary<string, object> DefaultTheme()
        {
            return Theme(0);
        }

        private static Dictionary<string, object> Preset(int index)
        {
            return Theme(index);
        }

        private static Dictionary<string, object> Theme(int index)
        {
            string[][] values = new string[][] {
                new string[] { "#0a246a", "#ffffff", "#dce7f7", "#d4d0c8", "#d4d0c8", "#0a246a", "#ffffff", "#ece9d8", "#003399", "#ffffff", "#202020", "#003399", "#0a246a" },
                new string[] { "#ff69b4", "#ffffff", "#ffe4f0", "#ffc0cb", "#ffb6c1", "#c71585", "#ffffff", "#ffe4ec", "#8b008b", "#4a0028", "#ffb6c1", "#ff69b4", "#c71585" },
                new string[] { "#001100", "#00ff00", "#008800", "#0a0a0a", "#1a1a1a", "#003300", "#00ff00", "#111111", "#00cc00", "#000000", "#00ff00", "#88ff88", "#003300" },
                new string[] { "#6600cc", "#ffff00", "#ccff00", "#ccccff", "#e0e0ff", "#9900ff", "#ffff00", "#ddddff", "#0000ff", "#220044", "#ccff00", "#ff00ff", "#6600cc" },
                new string[] { "#5c0011", "#ffd700", "#e8b4b8", "#8b4557", "#6b2038", "#4a0010", "#ffd700", "#d4a0a0", "#4a0010", "#1a0508", "#e8c4c4", "#ff6b8a", "#722f37" },
                new string[] { "#0032db", "#ffffff", "#d6f6ff", "#bdeaf2", "#dff8fa", "#0078c8", "#ffffff", "#e8f8ed", "#0066cc", "#003b67", "#dbfff5", "#b4ff64", "#3b8d24" }
            };
            int safeIndex = index < 0 || index >= values.Length ? 0 : index;
            Dictionary<string, object> result = MakeObject();
            for (int i = 0; i < ThemeKeys.Length; i++) result[ThemeKeys[i]] = values[safeIndex][i];
            return result;
        }

        private sealed class ProfilePostItem
        {
            public readonly long Id;
            public readonly string Content;
            public readonly string Date;

            public ProfilePostItem(object value)
            {
                Id = LongValue(JsonValue.Get(value, "id"));
                Content = JsonValue.String(value, "content");
                DateTime parsed;
                Date = DateTime.TryParse(JsonValue.String(value, "created_at"),
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal, out parsed)
                    ? parsed.ToString("dd.MM.yyyy HH:mm") : "Дата неизвестна";
            }

            public override string ToString() { return Date + " • " + TrimPreview(OneLine(Content), 70); }
        }

        private sealed class FriendItem
        {
            public readonly int Id;
            public readonly string Name;
            private readonly bool online;

            public FriendItem(Dictionary<string, object> value)
            {
                Id = JsonValue.Int(value, "id");
                Name = JsonValue.String(value, "username");
                online = JsonValue.Bool(value, "online");
            }

            public override string ToString() { return Name + (online ? " (в сети)" : " (не в сети)"); }
        }

        private sealed class RequestItem
        {
            public readonly int Id;
            public readonly int UserId;
            private readonly string name;

            public RequestItem(Dictionary<string, object> value)
            {
                Id = JsonValue.Int(value, "id");
                UserId = JsonValue.Int(value, "user_id");
                name = JsonValue.String(value, "username");
            }

            public override string ToString() { return name; }
        }
    }
}
