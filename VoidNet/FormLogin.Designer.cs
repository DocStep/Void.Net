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
        LoginTextField = new TextBox();
        LoginButton = new Button();
        StatusText = new Label();
        LoginText = new Label();
        PasswordText = new Label();
        PasswordTextField = new TextBox();
        NewPasswordText = new Label();
        NewPasswordTextField = new TextBox();
        HostCheckBox = new CheckBox();
        AutoLoginCheckBox = new CheckBox();
        SuspendLayout();
        // 
        // LoginTextField
        // 
        LoginTextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        LoginTextField.BackColor = Color.FromArgb(16, 16, 16);
        LoginTextField.BorderStyle = BorderStyle.None;
        LoginTextField.Font = new Font("Consolas", 12F);
        LoginTextField.ForeColor = Color.FromArgb(227, 208, 255);
        LoginTextField.Location = new Point(13, 32);
        LoginTextField.Margin = new Padding(4);
        LoginTextField.Name = "LoginTextField";
        LoginTextField.Size = new Size(358, 19);
        LoginTextField.TabIndex = 0;
        LoginTextField.KeyDown += LoginTextField_KeyDown;
        // 
        // LoginButton
        // 
        LoginButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        LoginButton.BackColor = Color.FromArgb(16, 16, 16);
        LoginButton.BackgroundImageLayout = ImageLayout.None;
        LoginButton.FlatAppearance.BorderSize = 0;
        LoginButton.FlatStyle = FlatStyle.Flat;
        LoginButton.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        LoginButton.ForeColor = Color.FromArgb(227, 208, 255);
        LoginButton.Location = new Point(13, 185);
        LoginButton.Margin = new Padding(4);
        LoginButton.Name = "LoginButton";
        LoginButton.Size = new Size(75, 23);
        LoginButton.TabIndex = 5;
        LoginButton.Text = "Login";
        LoginButton.UseCompatibleTextRendering = true;
        LoginButton.UseVisualStyleBackColor = false;
        LoginButton.Click += LoginButton_Click;
        // 
        // StatusText
        // 
        StatusText.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        StatusText.AutoSize = true;
        StatusText.Font = new Font("Consolas", 12F);
        StatusText.ForeColor = Color.FromArgb(227, 208, 255);
        StatusText.Location = new Point(96, 187);
        StatusText.Margin = new Padding(4, 0, 4, 0);
        StatusText.Name = "StatusText";
        StatusText.Size = new Size(108, 19);
        StatusText.TabIndex = 6;
        StatusText.Text = "Waiting...1";
        // 
        // LoginText
        // 
        LoginText.AutoSize = true;
        LoginText.Font = new Font("Consolas", 12F);
        LoginText.ForeColor = Color.FromArgb(227, 208, 255);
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
        PasswordText.ForeColor = Color.FromArgb(227, 208, 255);
        PasswordText.Location = new Point(13, 55);
        PasswordText.Margin = new Padding(4, 0, 4, 0);
        PasswordText.Name = "PasswordText";
        PasswordText.Size = new Size(81, 19);
        PasswordText.TabIndex = 9;
        PasswordText.Text = "Password";
        // 
        // PasswordTextField
        // 
        PasswordTextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        PasswordTextField.BackColor = Color.FromArgb(16, 16, 16);
        PasswordTextField.BorderStyle = BorderStyle.None;
        PasswordTextField.Font = new Font("Consolas", 12F);
        PasswordTextField.ForeColor = Color.FromArgb(227, 208, 255);
        PasswordTextField.Location = new Point(13, 78);
        PasswordTextField.Margin = new Padding(4);
        PasswordTextField.Name = "PasswordTextField";
        PasswordTextField.Size = new Size(358, 19);
        PasswordTextField.TabIndex = 10;
        PasswordTextField.UseSystemPasswordChar = true;
        // 
        // NewPasswordText
        // 
        NewPasswordText.AutoSize = true;
        NewPasswordText.Font = new Font("Consolas", 12F);
        NewPasswordText.ForeColor = Color.FromArgb(227, 208, 255);
        NewPasswordText.Location = new Point(13, 101);
        NewPasswordText.Margin = new Padding(4, 0, 4, 0);
        NewPasswordText.Name = "NewPasswordText";
        NewPasswordText.Size = new Size(180, 19);
        NewPasswordText.TabIndex = 11;
        NewPasswordText.Text = "Repeat/New password";
        // 
        // NewPasswordTextField
        // 
        NewPasswordTextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        NewPasswordTextField.BackColor = Color.FromArgb(16, 16, 16);
        NewPasswordTextField.BorderStyle = BorderStyle.None;
        NewPasswordTextField.Font = new Font("Consolas", 12F);
        NewPasswordTextField.ForeColor = Color.FromArgb(227, 208, 255);
        NewPasswordTextField.Location = new Point(13, 124);
        NewPasswordTextField.Margin = new Padding(4);
        NewPasswordTextField.Name = "NewPasswordTextField";
        NewPasswordTextField.Size = new Size(358, 19);
        NewPasswordTextField.TabIndex = 12;
        NewPasswordTextField.UseSystemPasswordChar = true;
        // 
        // HostCheckBox
        // 
        HostCheckBox.AutoSize = true;
        HostCheckBox.Checked = true;
        HostCheckBox.CheckState = CheckState.Checked;
        HostCheckBox.FlatStyle = FlatStyle.Flat;
        HostCheckBox.Location = new Point(310, 150);
        HostCheckBox.Name = "HostCheckBox";
        HostCheckBox.Size = new Size(61, 23);
        HostCheckBox.TabIndex = 13;
        HostCheckBox.Text = "Host";
        HostCheckBox.UseVisualStyleBackColor = true;
        // 
        // AutoLoginCheckBox
        // 
        AutoLoginCheckBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        AutoLoginCheckBox.AutoSize = true;
        AutoLoginCheckBox.FlatStyle = FlatStyle.Flat;
        AutoLoginCheckBox.Location = new Point(13, 150);
        AutoLoginCheckBox.Name = "AutoLoginCheckBox";
        AutoLoginCheckBox.Size = new Size(115, 23);
        AutoLoginCheckBox.TabIndex = 14;
        AutoLoginCheckBox.Text = "Auto login";
        AutoLoginCheckBox.UseVisualStyleBackColor = true;
        // 
        // FormLogin
        // 
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(384, 221);
        Controls.Add(AutoLoginCheckBox);
        Controls.Add(HostCheckBox);
        Controls.Add(NewPasswordTextField);
        Controls.Add(NewPasswordText);
        Controls.Add(PasswordTextField);
        Controls.Add(PasswordText);
        Controls.Add(LoginText);
        Controls.Add(StatusText);
        Controls.Add(LoginButton);
        Controls.Add(LoginTextField);
        Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        ForeColor = Color.FromArgb(227, 208, 255);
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

    private TextBox LoginTextField;
    private Button LoginButton;
    private Label StatusText;
    private Label LoginText;
    private Label PasswordText;
    private TextBox PasswordTextField;
    private Label NewPasswordText;
    private TextBox NewPasswordTextField;
    private CheckBox HostCheckBox;
    private CheckBox AutoLoginCheckBox;
}
