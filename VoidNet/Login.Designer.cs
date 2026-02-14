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
        LoginTextField = new TextBox();
        LoginButton = new Button();
        SuspendLayout();
        // 
        // LoginTextField
        // 
        LoginTextField.BackColor = Color.FromArgb(16, 16, 16);
        LoginTextField.Font = new Font("Segoe UI", 12F);
        LoginTextField.ForeColor = Color.FromArgb(224, 224, 224);
        LoginTextField.Location = new Point(12, 12);
        LoginTextField.Name = "LoginTextField";
        LoginTextField.Size = new Size(200, 29);
        LoginTextField.TabIndex = 0;
        LoginTextField.Text = "Doc";
        LoginTextField.KeyDown += LoginTextField_KeyDown;
        // 
        // LoginButton
        // 
        LoginButton.BackColor = Color.FromArgb(16, 16, 16);
        LoginButton.FlatStyle = FlatStyle.Flat;
        LoginButton.ForeColor = Color.FromArgb(224, 224, 224);
        LoginButton.Location = new Point(12, 47);
        LoginButton.Name = "LoginButton";
        LoginButton.Size = new Size(75, 29);
        LoginButton.TabIndex = 5;
        LoginButton.Text = "Login";
        LoginButton.UseVisualStyleBackColor = false;
        LoginButton.Click += LoginButton_Click;
        // 
        // Login
        // 
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.FromArgb(16, 16, 16);
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(219, 89);
        Controls.Add(LoginButton);
        Controls.Add(LoginTextField);
        MaximumSize = new Size(235, 128);
        MinimumSize = new Size(235, 128);
        Name = "Login";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Login";
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private TextBox LoginTextField;
    private Button LoginButton;
}
