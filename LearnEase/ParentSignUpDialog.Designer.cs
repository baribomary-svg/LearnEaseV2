namespace LearnEase;

public partial class ParentSignUpDialog
{
    private System.ComponentModel.IContainer? components = null;
    private Guna.UI2.WinForms.Guna2TextBox fullName = null!;
    private Guna.UI2.WinForms.Guna2TextBox email = null!;
    private Guna.UI2.WinForms.Guna2TextBox phone = null!;
    private Guna.UI2.WinForms.Guna2TextBox password = null!;
    private Guna.UI2.WinForms.Guna2TextBox confirmPassword = null!;
    private CheckBox showPassword = null!;
    private Guna.UI2.WinForms.Guna2Button createAccountButton = null!;
    private LinkLabel backToSignInLink = null!;
    private TableLayoutPanel mainLayout = null!;
    private Guna.UI2.WinForms.Guna2Panel brandPanel = null!;
    private TableLayoutPanel brandLayout = null!;
    private Panel formPanel = null!;
    private TableLayoutPanel formLayout = null!;
    private TableLayoutPanel fullNameField = null!;
    private TableLayoutPanel emailField = null!;
    private TableLayoutPanel phoneField = null!;
    private TableLayoutPanel passwordField = null!;
    private TableLayoutPanel confirmPasswordField = null!;
    private Label brandNameLabel = null!;
    private Label portalLabel = null!;
    private Label brandHeadlineLabel = null!;
    private Label brandDescriptionLabel = null!;
    private Label brandFooterLabel = null!;
    private Label eyebrowLabel = null!;
    private Label headingLabel = null!;
    private Label descriptionLabel = null!;
    private Label fullNameLabel = null!;
    private Label emailLabel = null!;
    private Label phoneLabel = null!;
    private Label passwordLabel = null!;
    private Label confirmPasswordLabel = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        mainLayout = new TableLayoutPanel();
        brandPanel = new Guna.UI2.WinForms.Guna2Panel();
        brandLayout = new TableLayoutPanel();
        brandNameLabel = new Label();
        portalLabel = new Label();
        brandHeadlineLabel = new Label();
        brandDescriptionLabel = new Label();
        brandFooterLabel = new Label();
        formPanel = new Panel();
        formLayout = new TableLayoutPanel();
        eyebrowLabel = new Label();
        headingLabel = new Label();
        descriptionLabel = new Label();
        fullNameField = new TableLayoutPanel();
        fullNameLabel = new Label();
        fullName = new Guna.UI2.WinForms.Guna2TextBox();
        emailField = new TableLayoutPanel();
        emailLabel = new Label();
        email = new Guna.UI2.WinForms.Guna2TextBox();
        phoneField = new TableLayoutPanel();
        phoneLabel = new Label();
        phone = new Guna.UI2.WinForms.Guna2TextBox();
        passwordField = new TableLayoutPanel();
        passwordLabel = new Label();
        password = new Guna.UI2.WinForms.Guna2TextBox();
        confirmPasswordField = new TableLayoutPanel();
        confirmPasswordLabel = new Label();
        confirmPassword = new Guna.UI2.WinForms.Guna2TextBox();
        showPassword = new CheckBox();
        createAccountButton = new Guna.UI2.WinForms.Guna2Button();
        backToSignInLink = new LinkLabel();
        mainLayout.SuspendLayout();
        brandPanel.SuspendLayout();
        brandLayout.SuspendLayout();
        formPanel.SuspendLayout();
        formLayout.SuspendLayout();
        fullNameField.SuspendLayout();
        emailField.SuspendLayout();
        phoneField.SuspendLayout();
        passwordField.SuspendLayout();
        confirmPasswordField.SuspendLayout();
        SuspendLayout();
        //
        // mainLayout
        //
        mainLayout.ColumnCount = 2;
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
        mainLayout.Controls.Add(brandPanel, 0, 0);
        mainLayout.Controls.Add(formPanel, 1, 0);
        mainLayout.Dock = DockStyle.Fill;
        mainLayout.Margin = Padding.Empty;
        mainLayout.Name = "mainLayout";
        mainLayout.RowCount = 1;
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        //
        // brandPanel
        //
        brandPanel.Controls.Add(brandLayout);
        brandPanel.Dock = DockStyle.Fill;
        brandPanel.FillColor = Color.Navy;
        brandPanel.Name = "brandPanel";
        brandPanel.Padding = new Padding(34);
        //
        // brandLayout
        //
        brandLayout.BackColor = Color.Transparent;
        brandLayout.ColumnCount = 1;
        brandLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        brandLayout.Controls.Add(brandNameLabel, 0, 0);
        brandLayout.Controls.Add(portalLabel, 0, 1);
        brandLayout.Controls.Add(brandHeadlineLabel, 0, 2);
        brandLayout.Controls.Add(brandDescriptionLabel, 0, 3);
        brandLayout.Controls.Add(brandFooterLabel, 0, 4);
        brandLayout.Dock = DockStyle.Fill;
        brandLayout.Margin = Padding.Empty;
        brandLayout.Name = "brandLayout";
        brandLayout.RowCount = 5;
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 18F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 10F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 28F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
        //
        // brandNameLabel
        //
        brandNameLabel.AutoEllipsis = true;
        brandNameLabel.BackColor = Color.Transparent;
        brandNameLabel.Dock = DockStyle.Fill;
        brandNameLabel.Font = new Font("Britannic Bold", 28F, FontStyle.Bold);
        brandNameLabel.ForeColor = Color.White;
        brandNameLabel.Name = "brandNameLabel";
        brandNameLabel.Text = "LearnEase";
        brandNameLabel.TextAlign = ContentAlignment.BottomLeft;
        //
        // portalLabel
        //
        portalLabel.BackColor = Color.Transparent;
        portalLabel.Dock = DockStyle.Fill;
        portalLabel.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
        portalLabel.ForeColor = Color.LightSkyBlue;
        portalLabel.Name = "portalLabel";
        portalLabel.Text = "PARENT PORTAL";
        portalLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // brandHeadlineLabel
        //
        brandHeadlineLabel.AutoEllipsis = true;
        brandHeadlineLabel.BackColor = Color.Transparent;
        brandHeadlineLabel.Dock = DockStyle.Fill;
        brandHeadlineLabel.Font = new Font("Bahnschrift", 23F, FontStyle.Bold);
        brandHeadlineLabel.ForeColor = Color.White;
        brandHeadlineLabel.Name = "brandHeadlineLabel";
        brandHeadlineLabel.Text = "A clearer path\nstarts here.";
        brandHeadlineLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // brandDescriptionLabel
        //
        brandDescriptionLabel.AutoEllipsis = true;
        brandDescriptionLabel.BackColor = Color.Transparent;
        brandDescriptionLabel.Dock = DockStyle.Fill;
        brandDescriptionLabel.Font = new Font("Segoe UI", 11F);
        brandDescriptionLabel.ForeColor = Color.AliceBlue;
        brandDescriptionLabel.Name = "brandDescriptionLabel";
        brandDescriptionLabel.Text = "Stay connected to your learner's progress, sessions, and resources.";
        brandDescriptionLabel.TextAlign = ContentAlignment.TopLeft;
        //
        // brandFooterLabel
        //
        brandFooterLabel.AutoEllipsis = true;
        brandFooterLabel.BackColor = Color.Transparent;
        brandFooterLabel.Dock = DockStyle.Fill;
        brandFooterLabel.Font = new Font("Bahnschrift", 8.5F, FontStyle.Bold);
        brandFooterLabel.ForeColor = Color.LightSkyBlue;
        brandFooterLabel.Name = "brandFooterLabel";
        brandFooterLabel.Text = "SUPPORTING EVERY STEP OF THE JOURNEY";
        brandFooterLabel.TextAlign = ContentAlignment.TopLeft;
        //
        // formPanel
        //
        formPanel.BackColor = Color.MintCream;
        formPanel.Controls.Add(formLayout);
        formPanel.Dock = DockStyle.Fill;
        formPanel.Name = "formPanel";
        formPanel.Padding = new Padding(36, 20, 36, 20);
        //
        // formLayout
        //
        formLayout.ColumnCount = 1;
        formLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        formLayout.Controls.Add(eyebrowLabel, 0, 0);
        formLayout.Controls.Add(headingLabel, 0, 1);
        formLayout.Controls.Add(descriptionLabel, 0, 2);
        formLayout.Controls.Add(fullNameField, 0, 3);
        formLayout.Controls.Add(emailField, 0, 4);
        formLayout.Controls.Add(phoneField, 0, 5);
        formLayout.Controls.Add(passwordField, 0, 6);
        formLayout.Controls.Add(confirmPasswordField, 0, 7);
        formLayout.Controls.Add(showPassword, 0, 8);
        formLayout.Controls.Add(createAccountButton, 0, 9);
        formLayout.Controls.Add(backToSignInLink, 0, 10);
        formLayout.Dock = DockStyle.Fill;
        formLayout.Margin = Padding.Empty;
        formLayout.Name = "formLayout";
        formLayout.RowCount = 11;
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 6F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 10F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 9F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 10.5F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 10.5F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 10.5F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 10.5F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 10.5F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 5.5F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 10F));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 7F));
        //
        // eyebrowLabel
        //
        eyebrowLabel.Dock = DockStyle.Fill;
        eyebrowLabel.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
        eyebrowLabel.ForeColor = Color.RoyalBlue;
        eyebrowLabel.Name = "eyebrowLabel";
        eyebrowLabel.Text = "GET STARTED";
        eyebrowLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // headingLabel
        //
        headingLabel.Dock = DockStyle.Fill;
        headingLabel.Font = new Font("Bahnschrift", 19F, FontStyle.Bold);
        headingLabel.ForeColor = Color.Navy;
        headingLabel.Name = "headingLabel";
        headingLabel.Text = "Create your parent account";
        headingLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // descriptionLabel
        //
        descriptionLabel.Dock = DockStyle.Fill;
        descriptionLabel.Font = new Font("Segoe UI", 10F);
        descriptionLabel.ForeColor = Color.FromArgb(65, 75, 92);
        descriptionLabel.Name = "descriptionLabel";
        descriptionLabel.Text = "Connect with your learner's LearnEase workspace.";
        descriptionLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // fullNameField
        //
        fullNameField.ColumnCount = 1;
        fullNameField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        fullNameField.Controls.Add(fullNameLabel, 0, 0);
        fullNameField.Controls.Add(fullName, 0, 1);
        fullNameField.Dock = DockStyle.Fill;
        fullNameField.Margin = new Padding(0, 3, 0, 3);
        fullNameField.Name = "fullNameField";
        fullNameField.RowCount = 2;
        fullNameField.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        fullNameField.RowStyles.Add(new RowStyle(SizeType.Percent, 66F));
        //
        // fullNameLabel
        //
        fullNameLabel.Dock = DockStyle.Fill;
        fullNameLabel.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
        fullNameLabel.ForeColor = Color.Navy;
        fullNameLabel.Name = "fullNameLabel";
        fullNameLabel.Text = "Full name";
        fullNameLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // fullName
        //
        fullName.BorderColor = Color.FromArgb(205, 218, 234);
        fullName.BorderRadius = 10;
        fullName.BorderThickness = 1;
        fullName.Dock = DockStyle.Fill;
        fullName.FocusedState.BorderColor = Color.RoyalBlue;
        fullName.Font = new Font("Segoe UI", 10F);
        fullName.ForeColor = Color.FromArgb(38, 53, 78);
        fullName.Margin = new Padding(0, 1, 0, 3);
        fullName.Name = "fullName";
        fullName.PlaceholderText = "Enter your full name";
        fullName.SelectedText = "";
        //
        // emailField
        //
        emailField.ColumnCount = 1;
        emailField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        emailField.Controls.Add(emailLabel, 0, 0);
        emailField.Controls.Add(email, 0, 1);
        emailField.Dock = DockStyle.Fill;
        emailField.Margin = new Padding(0, 3, 0, 3);
        emailField.Name = "emailField";
        emailField.RowCount = 2;
        emailField.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        emailField.RowStyles.Add(new RowStyle(SizeType.Percent, 66F));
        //
        // emailLabel
        //
        emailLabel.Dock = DockStyle.Fill;
        emailLabel.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
        emailLabel.ForeColor = Color.Navy;
        emailLabel.Name = "emailLabel";
        emailLabel.Text = "Email address";
        emailLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // email
        //
        email.BorderColor = Color.FromArgb(205, 218, 234);
        email.BorderRadius = 10;
        email.BorderThickness = 1;
        email.Dock = DockStyle.Fill;
        email.FocusedState.BorderColor = Color.RoyalBlue;
        email.Font = new Font("Segoe UI", 10F);
        email.ForeColor = Color.FromArgb(38, 53, 78);
        email.Margin = new Padding(0, 1, 0, 3);
        email.Name = "email";
        email.PlaceholderText = "name@example.com";
        email.SelectedText = "";
        //
        // phoneField
        //
        phoneField.ColumnCount = 1;
        phoneField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        phoneField.Controls.Add(phoneLabel, 0, 0);
        phoneField.Controls.Add(phone, 0, 1);
        phoneField.Dock = DockStyle.Fill;
        phoneField.Margin = new Padding(0, 3, 0, 3);
        phoneField.Name = "phoneField";
        phoneField.RowCount = 2;
        phoneField.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        phoneField.RowStyles.Add(new RowStyle(SizeType.Percent, 66F));
        //
        // phoneLabel
        //
        phoneLabel.Dock = DockStyle.Fill;
        phoneLabel.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
        phoneLabel.ForeColor = Color.Navy;
        phoneLabel.Name = "phoneLabel";
        phoneLabel.Text = "Contact number";
        phoneLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // phone
        //
        phone.BorderColor = Color.FromArgb(205, 218, 234);
        phone.BorderRadius = 10;
        phone.BorderThickness = 1;
        phone.Dock = DockStyle.Fill;
        phone.FocusedState.BorderColor = Color.RoyalBlue;
        phone.Font = new Font("Segoe UI", 10F);
        phone.ForeColor = Color.FromArgb(38, 53, 78);
        phone.Margin = new Padding(0, 1, 0, 3);
        phone.Name = "phone";
        phone.PlaceholderText = "Contact number";
        phone.SelectedText = "";
        //
        // passwordField
        //
        passwordField.ColumnCount = 1;
        passwordField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        passwordField.Controls.Add(passwordLabel, 0, 0);
        passwordField.Controls.Add(password, 0, 1);
        passwordField.Dock = DockStyle.Fill;
        passwordField.Margin = new Padding(0, 3, 0, 3);
        passwordField.Name = "passwordField";
        passwordField.RowCount = 2;
        passwordField.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        passwordField.RowStyles.Add(new RowStyle(SizeType.Percent, 66F));
        //
        // passwordLabel
        //
        passwordLabel.Dock = DockStyle.Fill;
        passwordLabel.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
        passwordLabel.ForeColor = Color.Navy;
        passwordLabel.Name = "passwordLabel";
        passwordLabel.Text = "Password";
        passwordLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // password
        //
        password.BorderColor = Color.FromArgb(205, 218, 234);
        password.BorderRadius = 10;
        password.BorderThickness = 1;
        password.Dock = DockStyle.Fill;
        password.FocusedState.BorderColor = Color.RoyalBlue;
        password.Font = new Font("Segoe UI", 10F);
        password.ForeColor = Color.FromArgb(38, 53, 78);
        password.Margin = new Padding(0, 1, 0, 3);
        password.Name = "password";
        password.PlaceholderText = "At least 8 characters";
        password.SelectedText = "";
        password.UseSystemPasswordChar = true;
        //
        // confirmPasswordField
        //
        confirmPasswordField.ColumnCount = 1;
        confirmPasswordField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        confirmPasswordField.Controls.Add(confirmPasswordLabel, 0, 0);
        confirmPasswordField.Controls.Add(confirmPassword, 0, 1);
        confirmPasswordField.Dock = DockStyle.Fill;
        confirmPasswordField.Margin = new Padding(0, 3, 0, 3);
        confirmPasswordField.Name = "confirmPasswordField";
        confirmPasswordField.RowCount = 2;
        confirmPasswordField.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        confirmPasswordField.RowStyles.Add(new RowStyle(SizeType.Percent, 66F));
        //
        // confirmPasswordLabel
        //
        confirmPasswordLabel.Dock = DockStyle.Fill;
        confirmPasswordLabel.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
        confirmPasswordLabel.ForeColor = Color.Navy;
        confirmPasswordLabel.Name = "confirmPasswordLabel";
        confirmPasswordLabel.Text = "Confirm password";
        confirmPasswordLabel.TextAlign = ContentAlignment.MiddleLeft;
        //
        // confirmPassword
        //
        confirmPassword.BorderColor = Color.FromArgb(205, 218, 234);
        confirmPassword.BorderRadius = 10;
        confirmPassword.BorderThickness = 1;
        confirmPassword.Dock = DockStyle.Fill;
        confirmPassword.FocusedState.BorderColor = Color.RoyalBlue;
        confirmPassword.Font = new Font("Segoe UI", 10F);
        confirmPassword.ForeColor = Color.FromArgb(38, 53, 78);
        confirmPassword.Margin = new Padding(0, 1, 0, 3);
        confirmPassword.Name = "confirmPassword";
        confirmPassword.PlaceholderText = "Re-enter your password";
        confirmPassword.SelectedText = "";
        confirmPassword.UseSystemPasswordChar = true;
        //
        // showPassword
        //
        showPassword.Anchor = AnchorStyles.Left;
        showPassword.AutoSize = true;
        showPassword.Font = new Font("Segoe UI", 9.5F);
        showPassword.ForeColor = Color.Navy;
        showPassword.Name = "showPassword";
        showPassword.Text = "Show passwords";
        //
        // createAccountButton
        //
        createAccountButton.BorderRadius = 10;
        createAccountButton.Cursor = Cursors.Hand;
        createAccountButton.Dock = DockStyle.Fill;
        createAccountButton.FillColor = Color.Navy;
        createAccountButton.Font = new Font("Bahnschrift", 12F, FontStyle.Bold);
        createAccountButton.ForeColor = Color.White;
        createAccountButton.Name = "createAccountButton";
        createAccountButton.Text = "Create parent account";
        //
        // backToSignInLink
        //
        backToSignInLink.ActiveLinkColor = Color.Navy;
        backToSignInLink.Dock = DockStyle.Fill;
        backToSignInLink.Font = new Font("Segoe UI", 9.5F);
        backToSignInLink.LinkColor = Color.RoyalBlue;
        backToSignInLink.Name = "backToSignInLink";
        backToSignInLink.Text = "Already have an account? Back to sign in";
        backToSignInLink.TextAlign = ContentAlignment.MiddleCenter;
        backToSignInLink.LinkClicked += BackToSignInLink_LinkClicked;
        //
        // ParentSignUpDialog
        //
        AcceptButton = createAccountButton;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.MintCream;
        CancelButton = null;
        ClientSize = new Size(1080, 700);
        Controls.Add(mainLayout);
        Font = new Font("Segoe UI", 10F);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        MinimumSize = new Size(860, 640);
        Name = "ParentSignUpDialog";
        StartPosition = FormStartPosition.CenterParent;
        Text = "LearnEase | Parent Sign Up";
        mainLayout.ResumeLayout(false);
        brandPanel.ResumeLayout(false);
        brandLayout.ResumeLayout(false);
        formPanel.ResumeLayout(false);
        formLayout.ResumeLayout(false);
        fullNameField.ResumeLayout(false);
        emailField.ResumeLayout(false);
        phoneField.ResumeLayout(false);
        passwordField.ResumeLayout(false);
        confirmPasswordField.ResumeLayout(false);
        ResumeLayout(false);
    }
}
