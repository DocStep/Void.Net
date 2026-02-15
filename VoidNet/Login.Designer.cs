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
        SuspendLayout();
        // 
        // LoginTextField
        // 
        LoginTextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        LoginTextField.BackColor = Color.FromArgb(16, 16, 16);
        LoginTextField.BorderStyle = BorderStyle.None;
        LoginTextField.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        LoginTextField.ForeColor = Color.FromArgb(224, 224, 224);
        LoginTextField.Location = new Point(12, 12);
        LoginTextField.Name = "LoginTextField";
        LoginTextField.Size = new Size(290, 19);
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
        LoginButton.ForeColor = Color.FromArgb(224, 224, 224);
        LoginButton.Location = new Point(12, 49);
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
        WaitingServerText.ForeColor = Color.FromArgb(224, 224, 224);
        WaitingServerText.Location = new Point(93, 49);
        WaitingServerText.Name = "WaitingServerText";
        WaitingServerText.Size = new Size(108, 19);
        WaitingServerText.TabIndex = 6;
        WaitingServerText.Text = "Waiting...1";
        // 
        // Login
        // 
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(314, 80);
        Controls.Add(WaitingServerText);
        Controls.Add(LoginButton);
        Controls.Add(LoginTextField);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        Icon = (Icon)resources.GetObject("$this.Icon");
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
}
