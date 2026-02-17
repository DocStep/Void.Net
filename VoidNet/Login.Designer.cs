namespace VoidNet;

partial class Login {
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
        System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Login));
        LoginTextField = new TextBox();
        LoginButton = new Button();
        WaitingServerText = new Label();
        LoginText = new Label();
        PasswordText = new Label();
        PasswordTextField = new TextBox();
        NewPasswordText = new Label();
        NewPasswordTextField = new TextBox();
        ChangePasswordButton = new Button();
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
        LoginTextField.Size = new Size(257, 19);
        LoginTextField.TabIndex = 0;
        LoginTextField.TextChanged += LoginTextField_TextChanged;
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
        LoginButton.Location = new Point(13, 183);
        LoginButton.Margin = new Padding(4);
        LoginButton.Name = "LoginButton";
        LoginButton.Size = new Size(75, 19);
        LoginButton.TabIndex = 5;
        LoginButton.Text = "Login";
        LoginButton.UseCompatibleTextRendering = true;
        LoginButton.UseVisualStyleBackColor = false;
        LoginButton.Click += LoginButton_Click;
        // 
        // WaitingServerText
        // 
        WaitingServerText.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        WaitingServerText.AutoSize = true;
        WaitingServerText.Font = new Font("Consolas", 12F);
        WaitingServerText.ForeColor = Color.FromArgb(227, 208, 255);
        WaitingServerText.Location = new Point(96, 183);
        WaitingServerText.Margin = new Padding(4, 0, 4, 0);
        WaitingServerText.Name = "WaitingServerText";
        WaitingServerText.Size = new Size(108, 19);
        WaitingServerText.TabIndex = 6;
        WaitingServerText.Text = "Waiting...1";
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
        PasswordTextField.Size = new Size(257, 19);
        PasswordTextField.TabIndex = 10;
        PasswordTextField.TextChanged += PasswordTextField_TextChanged;
        // 
        // NewPasswordText
        // 
        NewPasswordText.AutoSize = true;
        NewPasswordText.Font = new Font("Consolas", 12F);
        NewPasswordText.ForeColor = Color.FromArgb(227, 208, 255);
        NewPasswordText.Location = new Point(13, 101);
        NewPasswordText.Margin = new Padding(4, 0, 4, 0);
        NewPasswordText.Name = "NewPasswordText";
        NewPasswordText.Size = new Size(117, 19);
        NewPasswordText.TabIndex = 11;
        NewPasswordText.Text = "New Password";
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
        NewPasswordTextField.Size = new Size(257, 19);
        NewPasswordTextField.TabIndex = 12;
        NewPasswordTextField.TextChanged += NewPasswordTextField_TextChanged;
        // 
        // ChangePasswordButton
        // 
        ChangePasswordButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        ChangePasswordButton.BackColor = Color.FromArgb(16, 16, 16);
        ChangePasswordButton.BackgroundImageLayout = ImageLayout.None;
        ChangePasswordButton.FlatAppearance.BorderSize = 0;
        ChangePasswordButton.FlatStyle = FlatStyle.Flat;
        ChangePasswordButton.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        ChangePasswordButton.ForeColor = Color.FromArgb(227, 208, 255);
        ChangePasswordButton.Location = new Point(120, 151);
        ChangePasswordButton.Margin = new Padding(4);
        ChangePasswordButton.Name = "ChangePasswordButton";
        ChangePasswordButton.Size = new Size(150, 19);
        ChangePasswordButton.TabIndex = 13;
        ChangePasswordButton.Text = "Change Password";
        ChangePasswordButton.UseCompatibleTextRendering = true;
        ChangePasswordButton.UseVisualStyleBackColor = false;
        ChangePasswordButton.Click += PasswordChangeButton_Click;
        // 
        // Login
        // 
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(283, 215);
        Controls.Add(ChangePasswordButton);
        Controls.Add(NewPasswordTextField);
        Controls.Add(NewPasswordText);
        Controls.Add(PasswordTextField);
        Controls.Add(PasswordText);
        Controls.Add(LoginText);
        Controls.Add(WaitingServerText);
        Controls.Add(LoginButton);
        Controls.Add(LoginTextField);
        Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        ForeColor = Color.FromArgb(227, 208, 255);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        Icon = (Icon)resources.GetObject("$this.Icon");
        Margin = new Padding(4);
        MaximizeBox = false;
        Name = "Login";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Void.Net Login";
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private TextBox LoginTextField;
    private Button LoginButton;
    private Label WaitingServerText;
    private Label LoginText;
    private Label PasswordText;
    private TextBox PasswordTextField;
    private Label NewPasswordText;
    private TextBox NewPasswordTextField;
    private Button ChangePasswordButton;
}
