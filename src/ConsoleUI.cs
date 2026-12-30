using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class SettingsForm
{
    readonly ToolTip hints = new ToolTip();
    readonly Timer settle = new Timer { Interval = 250 };
    readonly ComboBox formBox = new ComboBox();
    bool adjusting, pendingCursor;
    int markDrawH, editorX, labelWidth;
    int boxHeight = 34;
    public static Color Ice = Color.FromArgb(231, 243, 248);
    public static Color Ink = Color.FromArgb(45, 58, 68);
    public static Color Field = Color.White;
    public static Color Line = Color.FromArgb(214, 226, 234);
    public static Color Muted = Color.FromArgb(90, 104, 116);
    public static Color Accent = Color.FromArgb(75, 168, 212);
    public static Color Track = Color.FromArgb(206, 222, 232);
    public static Color FillOff = Color.FromArgb(170, 186, 196);
    public static Color BtnBorder = Color.FromArgb(196, 214, 224);
    public static Color BtnOver = Color.FromArgb(220, 236, 244);
    public static Color BtnDown = Color.FromArgb(206, 228, 238);
    public static Color SectionBar = Color.FromArgb(150, 200, 226);
    public static bool warmTheme;
    bool logoGirl;

    // Form 4 (the girl) repaints the whole console from ice-blue to warm
    // apricot / orange; every other form keeps the original ice palette.
    public static void SetTheme(bool warm)
    {
        warmTheme = warm;
        if (warm)
        {
            Ice = Color.FromArgb(255, 244, 229);
            Ink = Color.FromArgb(92, 62, 38);
            Field = Color.FromArgb(255, 250, 242);
            Line = Color.FromArgb(240, 214, 182);
            Muted = Color.FromArgb(150, 116, 84);
            Accent = Color.FromArgb(240, 150, 60);
            Track = Color.FromArgb(244, 222, 196);
            FillOff = Color.FromArgb(210, 190, 168);
            BtnBorder = Color.FromArgb(236, 204, 168);
            BtnOver = Color.FromArgb(252, 232, 206);
            BtnDown = Color.FromArgb(248, 220, 186);
            SectionBar = Color.FromArgb(240, 160, 80);
        }
        else
        {
            Ice = Color.FromArgb(231, 243, 248);
            Ink = Color.FromArgb(45, 58, 68);
            Field = Color.White;
            Line = Color.FromArgb(214, 226, 234);
            Muted = Color.FromArgb(90, 104, 116);
            Accent = Color.FromArgb(75, 168, 212);
            Track = Color.FromArgb(206, 222, 232);
            FillOff = Color.FromArgb(170, 186, 196);
            BtnBorder = Color.FromArgb(196, 214, 224);
            BtnOver = Color.FromArgb(220, 236, 244);
            BtnDown = Color.FromArgb(206, 228, 238);
            SectionBar = Color.FromArgb(150, 200, 226);
        }
    }

    void RefreshTheme()
    {
        BackColor = Ice;
        ForeColor = Ink;
        foreach (Control c in Controls)
        {
            if (c is Label) { c.BackColor = Ice; c.ForeColor = Ink; }
            else if (c is Button)
            {
                var b = (Button)c;
                b.BackColor = Field; b.ForeColor = Ink;
                b.FlatAppearance.BorderColor = BtnBorder;
                b.FlatAppearance.MouseOverBackColor = BtnOver;
                b.FlatAppearance.MouseDownBackColor = BtnDown;
            }
            else if (c is ComboBox) { c.BackColor = Field; c.ForeColor = Ink; }
            else if (c is IceSlider) { c.BackColor = Ice; c.Invalidate(); }
            else if (c is MarkButton) { c.BackColor = Ice; c.Invalidate(); }
            else if (c is Panel && c != colorSwatch) { c.BackColor = SectionBar; }
            else if (c is CheckBox) { c.BackColor = Ice; c.ForeColor = Ink; ((CheckBox)c).FlatStyle = FlatStyle.Flat; }
        }
        RefreshUpdateButton();
        Invalidate();
    }

    void BuildConsole()
    {
        SuspendLayout();
        Font = new Font("Microsoft YaHei UI", 9f);
        BackColor = Ice;
        ForeColor = Ink;
        boxHeight = TextRenderer.MeasureText("选择颜色", Font).Height + 16;
        if (boxHeight < 28) boxHeight = 28;
        labelWidth = TextRenderer.MeasureText("隐藏快捷键", Font).Width + 16;
        editorX = 28 + labelWidth;
        int valueW = TextRenderer.MeasureText("420", Font).Width + 16;
        int sliderW = 220;
        int clientW = editorX + sliderW + 10 + valueW + 28;
        int hotkeyW = ButtonWidth("请按两个键");
        int hideW = ButtonWidth("隐藏人物");
        int rowW = editorX + hotkeyW + 12 + hideW + 28;
        if (clientW < rowW) clientW = rowW;
        int colorW = ButtonWidth("选择颜色");
        int colorRow = editorX + colorW + 8 + boxHeight + 28;
        if (clientW < colorRow) clientW = colorRow;
        if (clientW < 460) clientW = 460;
        ClientSize = new Size(clientW, 720);

        int chrome = boxHeight;
        if (chrome > 32) chrome = 32;
        if (chrome < 26) chrome = 26;
        closeButton.CloseMark = true;
        closeButton.SetBounds(clientW - 16 - chrome, 12, chrome, chrome);
        minButton.SetBounds(closeButton.Left - 6 - chrome, 12, chrome, chrome);
        Controls.Add(minButton);
        Controls.Add(closeButton);

        Icon = pendant.AppIcon;
        startHidden = StartedInTray();

        int bodyH = boxHeight * 2 + 4;
        if (bodyH < 64) bodyH = 64;
        markDrawH = bodyH * 380 / 242;
        hairlineY = 12 + markDrawH + 12;
        int y = hairlineY + 14;
        int gap = 8;
        int right = clientW - 28;
        int fieldW = right - editorX;
        if (fieldW > 280) fieldW = 280;

        SetupBar(ropeBar, 0, 1000, 120);
        SetupBar(sizeBar, 30, 420, 190);
        SetupBar(cursorSizeBar, 16, 128, 32);
        PrepareButton(colorButton);
        colorButton.Text = "选择颜色";
        PrepareCombo(formBox);
        formBox.Items.AddRange(new object[] { "经典", "蹲跳", "互动", "甜品师" });
        if (pendant.HasDoctor) formBox.Items.Add("宠物医生");
        if (pendant.HasCowboy) formBox.Items.Add("西部牛仔");
        if (pendant.HasShanghai) formBox.Items.Add("上海滩绅士");
        if (pendant.HasSheep) formBox.Items.Add("绵羊卷");
        formBox.SelectedIndex = 0;
        formBox.SelectedIndexChanged += delegate { if (!loading) ApplyAll(false); };
        PrepareCombo(cursorBox);
        cursorBox.Items.AddRange(new object[] { "系统默认", "Ice", "Pixel", "Frost's Descent" });
        cursorBox.SelectedIndex = 0;
        PrepareButton(hotkeyButton);
        hotkeyButton.Text = "F8";
        PrepareButton(hideButton);
        hideButton.Text = "隐藏人物";
        Controls.Add(hideButton);

        y = AddSection(y, "角色");
        AddRow(y, "人物大小", sizeBar, sliderW, false);
        PlaceValue(sizeValue, y, sliderW, valueW);
        y += boxHeight + gap;
        AddRow(y, "形态", formBox, fieldW < 180 ? fieldW : 180, true);
        y += boxHeight + gap;
        AddRow(y, "隐藏快捷键", hotkeyButton, hotkeyW, true);
        FitButton(hotkeyButton, "请按两个键");
        FitButton(hideButton, "隐藏人物");
        hideButton.SetBounds(right - hideButton.Width, y, hideButton.Width, boxHeight);
        y += boxHeight + 14;

        y = AddSection(y, "绳子");
        AddRow(y, "绳子长度", ropeBar, sliderW, false);
        PlaceValue(ropeValue, y, sliderW, valueW);
        y += boxHeight + gap;
        AddRow(y, "绳子颜色", colorButton, colorW, true);
        FitButton(colorButton, "选择颜色");
        colorSwatch.BorderStyle = BorderStyle.FixedSingle;
        colorSwatch.SetBounds(colorButton.Right + 8, colorButton.Top, boxHeight, boxHeight);
        Controls.Add(colorSwatch);
        ShowRopeColor();
        y += boxHeight + 14;

        y = AddSection(y, "光标");
        AddRow(y, "光标", cursorBox, fieldW < 180 ? fieldW : 180, true);
        y += boxHeight + gap;
        AddRow(y, "光标大小", cursorSizeBar, sliderW, false);
        PlaceValue(cursorSizeValue, y, sliderW, valueW);
        y += boxHeight + 14;

        startupBox.Text = "开机自启动";
        startupBox.AutoSize = true;
        startupBox.BackColor = Ice;
        startupBox.ForeColor = Ink;
        startupBox.SetBounds(28, y + 4, 120, boxHeight);
        Controls.Add(startupBox);
        backgroundBox.Text = "后台运行";
        backgroundBox.AutoSize = true;
        backgroundBox.BackColor = Ice;
        backgroundBox.ForeColor = Ink;
        backgroundBox.SetBounds(168, y + 4, 120, boxHeight);
        Controls.Add(backgroundBox);
        // Tiny update button pinned to the bottom-right corner; themed by
        // RefreshTheme like every other button (ice for forms 1-3, warm for 4).
        PrepareButton(updateButton);
        updateButton.Text = "检查更新";
        updateButton.AutoSize = true;
        updateButton.SetBounds(right - 88, y + 4, 88, boxHeight);
        Controls.Add(updateButton);
        updateButton.Click += delegate { ClickUpdate(); };
        updateButton.Paint += delegate(object s, PaintEventArgs e) { PaintUpdateBadge(e.Graphics); };
        y += boxHeight + 20;
        ClientSize = new Size(clientW, y);

        hints.SetToolTip(updateButton, "Coldy v" + Program.AppVersion);
        settle.Tick += delegate {
            settle.Stop();
            if (pendingCursor) { ApplyCursor(); pendingCursor = false; }
            SaveSettings();
        };
        ResumeLayout(false);
    }

    void ChangeSlider(bool cursor)
    {
        if (loading) return;
        adjusting = true;
        try { ApplyAll(false); }
        finally { adjusting = false; }
        pendingCursor |= cursor;
        settle.Stop();
        settle.Start();
    }

    void StopConsole()
    {
        settle.Dispose();
        hints.Dispose();
        StopUpdate();
    }

    void MatchBoxHeights()
    {
        int item = boxHeight - 8;
        if (item < 8) item = 8;
        formBox.ItemHeight = item;
        cursorBox.ItemHeight = item;
        colorButton.Height = boxHeight;
        hotkeyButton.Height = boxHeight;
        hideButton.Height = boxHeight;
        formBox.Height = boxHeight;
        cursorBox.Height = boxHeight;
        colorSwatch.SetBounds(colorButton.Right + 8, colorButton.Top, boxHeight, boxHeight);
        hideButton.Top = hotkeyButton.Top;
    }

    int AddSection(int y, string title)
    {
        var bar = new Panel();
        bar.BackColor = SectionBar;
        bar.SetBounds(28, y + 5, 3, 14);
        Controls.Add(bar);
        var label = new Label();
        label.Text = title;
        label.AutoSize = false;
        label.BackColor = Ice;
        label.ForeColor = Ink;
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.SetBounds(38, y, 160, 22);
        Controls.Add(label);
        return y + 22;
    }

    void AddRow(int y, string caption, Control editor, int editorWidth, bool box)
    {
        var label = new Label();
        label.Text = caption;
        label.AutoSize = false;
        label.BackColor = Ice;
        label.ForeColor = Ink;
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.SetBounds(28, y, labelWidth, boxHeight);
        int editorH = box ? boxHeight : editor.Height;
        int editorY = y + (boxHeight - editorH) / 2;
        editor.SetBounds(editorX, editorY, editorWidth, editorH);
        Controls.Add(label);
        Controls.Add(editor);
    }

    void PlaceValue(Label label, int y, int sliderW, int valueW)
    {
        label.AutoSize = false;
        label.BackColor = Ice;
        label.ForeColor = Ink;
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.SetBounds(editorX + sliderW + 10, y, valueW, boxHeight);
        Controls.Add(label);
    }

    int ButtonWidth(string text)
    {
        int width = TextRenderer.MeasureText(text, Font).Width + 28;
        if (width < 96) width = 96;
        return width;
    }

    void FitButton(Button button, string text)
    {
        Size measured = TextRenderer.MeasureText(text, Font);
        int width = measured.Width + 28;
        if (width < 96) width = 96;
        button.SetBounds(button.Left, button.Top, width, boxHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int top = 12;
        // Top-left corner: just the wordmark, no live character preview.
        if (logo != null && logo.Width > 0 && logo.Height > 0)
        {
            int maxW = minButton.Left - 12 - 28;
            if (maxW < 40) maxW = 40;
            float ls = Math.Min((float)maxW / logo.Width, (float)markDrawH / logo.Height);
            int lw = (int)Math.Round(logo.Width * ls);
            int lh = (int)Math.Round(logo.Height * ls);
            if (lw > 0 && lh > 0)
            {
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                e.Graphics.DrawImage(logo,
                    new Rectangle(28, top + (markDrawH - lh) / 2, lw, lh));
            }
        }
        using (var pen = new Pen(Line))
            e.Graphics.DrawLine(pen, 28, hairlineY, ClientSize.Width - 28, hairlineY);
    }

    void PositionUpdateButton()
    {
        updateButton.Left = ClientSize.Width - 28 - updateButton.Width;
        updateButton.Top = startupBox.Top + (startupBox.Height - updateButton.Height) / 2;
    }

    void RefreshUpdateButton()
    {
        updateButton.ForeColor = available == null ? Ink : Accent;
        PositionUpdateButton();
        updateButton.Invalidate();
    }

    void PaintUpdateBadge(Graphics g)
    {
        if (available == null) return;
        using (var b = new SolidBrush(Accent))
            g.FillEllipse(b, updateButton.Width - 10, 3, 7, 7);
    }
}
