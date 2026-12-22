namespace VoidNet;

partial class FormLogin {
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose (bool disposing) {
        if (disposing && (components != null)) {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent () {
        System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormLogin));
        Login_TextField = new TextBox();
        Login_Button = new Button();
        Status_Text = new Label();
        LoginText = new Label();
        PasswordText = new Label();
        Password_TextField = new TextBox();
        NewPasswordText = new Label();
        NewPassword_TextField = new TextBox();
        Host_CheckBox = new CheckBox();
        AutoLogin_CheckBox = new CheckBox();
        SuspendLayout();
        // 
        // LoginTextField
        // 
        Login_TextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Login_TextField.BackColor = Color.FromArgb(16, 16, 16);
        Login_TextField.BorderStyle = BorderStyle.None;
        Login_TextField.Font = new Font("Consolas", 12F);
        Login_TextField.ForeColor = Color.FromArgb(227, 208, 255);
        Login_TextField.Location = new Point(13, 32);
        Login_TextField.Margin = new Padding(4);
        Login_TextField.Name = "LoginTextField";
        Login_TextField.Size = new Size(358, 19);
        Login_TextField.TabIndex = 0;
        Login_TextField.KeyDown += LoginTextField_KeyDown;
        // 
        // LoginButton
        // 
        Login_Button.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        Login_Button.BackColor = Color.FromArgb(16, 16, 16);
        Login_Button.BackgroundImageLayout = ImageLayout.None;
        Login_Button.FlatAppearance.BorderSize = 0;
        Login_Button.FlatStyle = FlatStyle.Flat;
        Login_Button.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        Login_Button.ForeColor = Color.FromArgb(230, 230, 230);
        Login_Button.Location = new Point(13, 185);
        Login_Button.Margin = new Padding(4);
        Login_Button.Name = "LoginButton";
        Login_Button.Size = new Size(75, 23);
        Login_Button.TabIndex = 5;
        Login_Button.Text = "Login";
        Login_Button.UseCompatibleTextRendering = true;
        Login_Button.UseVisualStyleBackColor = false;
        Login_Button.Click += LoginButton_Click;
        // 
        // StatusText
        // 
        Status_Text.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        Status_Text.AutoSize = true;
        Status_Text.Font = new Font("Consolas", 12F);
        Status_Text.ForeColor = Color.FromArgb(230, 230, 230);
        Status_Text.Location = new Point(96, 187);
        Status_Text.Margin = new Padding(4, 0, 4, 0);
        Status_Text.Name = "StatusText";
        Status_Text.Size = new Size(108, 19);
        Status_Text.TabIndex = 6;
        Status_Text.Text = "Waiting...1";
        // 
        // LoginText
        // 
        LoginText.AutoSize = true;
        LoginText.Font = new Font("Consolas", 12F);
        LoginText.ForeColor = Color.FromArgb(230, 230, 230);
        LoginText.Location = new Point(13, 9);
        LoginText.Margin = new Padding(4, 0, 4, 0);
        LoginText.Name = "LoginText";
        LoginText.Size = new Size(45, 19);
        LoginText.TabIndex = 8;
        LoginText.Text = "Name";
        // 
        // PasswordText
        // 
        PasswordText.AutoSize = true;
        PasswordText.Font = new Font("Consolas", 12F);
        PasswordText.ForeColor = Color.FromArgb(230, 230, 230);
        PasswordText.Location = new Point(13, 55);
        PasswordText.Margin = new Padding(4, 0, 4, 0);
        PasswordText.Name = "PasswordText";
        PasswordText.Size = new Size(81, 19);
        PasswordText.TabIndex = 9;
        PasswordText.Text = "Password";
        // 
        // PasswordTextField
        // 
        Password_TextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Password_TextField.BackColor = Color.FromArgb(16, 16, 16);
        Password_TextField.BorderStyle = BorderStyle.None;
        Password_TextField.Font = new Font("Consolas", 12F);
        Password_TextField.ForeColor = Color.FromArgb(227, 208, 255);
        Password_TextField.Location = new Point(13, 78);
        Password_TextField.Margin = new Padding(4);
        Password_TextField.Name = "PasswordTextField";
        Password_TextField.Size = new Size(358, 19);
        Password_TextField.TabIndex = 10;
        Password_TextField.UseSystemPasswordChar = true;
        // 
        // NewPasswordText
        // 
        NewPasswordText.AutoSize = true;
        NewPasswordText.Font = new Font("Consolas", 12F);
        NewPasswordText.ForeColor = Color.FromArgb(230, 230, 230);
        NewPasswordText.Location = new Point(13, 101);
        NewPasswordText.Margin = new Padding(4, 0, 4, 0);
        NewPasswordText.Name = "NewPasswordText";
        NewPasswordText.Size = new Size(180, 19);
        NewPasswordText.TabIndex = 11;
        NewPasswordText.Text = "Repeat password: register / change";
        // 
        // NewPasswordTextField
        // 
        NewPassword_TextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        NewPassword_TextField.BackColor = Color.FromArgb(16, 16, 16);
        NewPassword_TextField.BorderStyle = BorderStyle.None;
        NewPassword_TextField.Font = new Font("Consolas", 12F);
        NewPassword_TextField.ForeColor = Color.FromArgb(227, 208, 255);
        NewPassword_TextField.Location = new Point(13, 124);
        NewPassword_TextField.Margin = new Padding(4);
        NewPassword_TextField.Name = "NewPasswordTextField";
        NewPassword_TextField.Size = new Size(358, 19);
        NewPassword_TextField.TabIndex = 12;
        NewPassword_TextField.UseSystemPasswordChar = true;
        // 
        // HostCheckBox
        // 
        Host_CheckBox.AutoSize = true;
        Host_CheckBox.Checked = true;
        Host_CheckBox.CheckState = CheckState.Checked;
        Host_CheckBox.FlatStyle = FlatStyle.Flat;
        Host_CheckBox.Location = new Point(310, 150);
        Host_CheckBox.Name = "HostCheckBox";
        Host_CheckBox.Size = new Size(61, 23);
        Host_CheckBox.TabIndex = 15;
        Host_CheckBox.Text = "Host";
        Host_CheckBox.UseVisualStyleBackColor = true;
        // 
        // AutoLoginCheckBox
        // 
        AutoLogin_CheckBox.AutoSize = true;
        AutoLogin_CheckBox.FlatStyle = FlatStyle.Flat;
        AutoLogin_CheckBox.Location = new Point(13, 150);
        AutoLogin_CheckBox.Name = "AutoLoginCheckBox";
        AutoLogin_CheckBox.Size = new Size(115, 23);
        AutoLogin_CheckBox.TabIndex = 16;
        AutoLogin_CheckBox.Text = "Auto login";
        AutoLogin_CheckBox.UseVisualStyleBackColor = true;
        // 
        // FormLogin
        // 
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(384, 221);
        Controls.Add(AutoLogin_CheckBox);
        Controls.Add(Host_CheckBox);
        Controls.Add(NewPassword_TextField);
        Controls.Add(NewPasswordText);
        Controls.Add(Password_TextField);
        Controls.Add(PasswordText);
        Controls.Add(LoginText);
        Controls.Add(Status_Text);
        Controls.Add(Login_Button);
        Controls.Add(Login_TextField);
        Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        ForeColor = Color.FromArgb(230, 230, 230);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        Icon = (Icon)resources.GetObject("$this.Icon");
        Margin = new Padding(4);
        MaximizeBox = false;
        Name = "FormLogin";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Void.Net Login";
        FormClosing += FormLogin_FormClosing;
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private TextBox Login_TextField;
    private Button Login_Button;
    private Label Status_Text;
    private Label LoginText;
    private Label PasswordText;
    private TextBox Password_TextField;
    private Label NewPasswordText;
    private TextBox NewPassword_TextField;
    private CheckBox Host_CheckBox;
    private CheckBox AutoLogin_CheckBox;
}
