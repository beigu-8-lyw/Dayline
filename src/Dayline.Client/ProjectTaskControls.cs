using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Dayline.Client;

/// <summary>
/// 项目待办事项行内交互组件：右侧「标签」滚轮选择器与「清单 ＋」下部缩进说明填写行。
/// 主窗口项目视图（MainWindow）与个人项目管理窗口（ProjectWindow）共用。
/// </summary>
internal static class ProjectTaskControls
{
    private const string InkPrimary = "#1D1D1F";
    private const string InkSecondary = "#6E6E73";
    private const string InkTertiary = "#86868B";
    private const string AccentBlue = "#007AFF";
    private const string AccentBlueHover = "#0066D6";
    private const string AccentBlueSoft = "#EAF3FF";
    private const string AccentRed = "#FF3B30";
    private const string SurfaceCanvas = "#FFFFFF";
    private const string SurfaceSidebar = "#F5F5F7";
    private const string SurfaceSecondary = "#F2F2F7";
    private const string SurfaceWheel = "#F8F8FA";
    private const string BorderCard = "#E5E5EA";
    private const string BorderLens = "#C9E0FF";

    private static readonly FontFamily UiFont = new("Segoe UI Variable, Microsoft YaHei UI, Segoe UI");
    private static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    private static SolidColorBrush BrushOf(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    public static (Button TagButton, Button AddCheckButton, UIElement ChecklistSection) CreateActionSuite(
        TaskApi api,
        TaskRow item,
        TagRow[] labels,
        bool editable,
        Func<Task> onChanged,
        Action<string>? onError = null)
    {
        var tagBtn = CreateCapsuleActionButton(
            glyph: "\uE8EC",
            text: item.Tags.Length > 0 ? $"标签 · {item.Tags.Length}" : "标签",
            accent: item.Tags.Length > 0,
            toolTip: "滚轮选择待办事项标签");

        var addCheckBtn = CreateCapsuleActionButton(
            glyph: null,
            text: "清单 ＋",
            accent: false,
            toolTip: "在下方缩进添加清单说明");
        addCheckBtn.Margin = new Thickness(0);
        tagBtn.Margin = new Thickness(0, 0, 6, 0);

        var (checklistSection, openComposer) = BuildChecklistSection(api, item, editable, onChanged, onError);

        tagBtn.Click += (_, e) =>
        {
            e.Handled = true;
            OpenTagWheelPopup(tagBtn, api, item, labels, onChanged, onError);
        };

        addCheckBtn.Click += (_, e) =>
        {
            e.Handled = true;
            openComposer();
        };

        if (!editable)
        {
            tagBtn.Visibility = Visibility.Collapsed;
            addCheckBtn.Visibility = Visibility.Collapsed;
        }

        return (tagBtn, addCheckBtn, checklistSection);
    }

    private static Button CreateCapsuleActionButton(string? glyph, string text, bool accent, string toolTip)
    {
        var normalBg = BrushOf(accent ? AccentBlueSoft : SurfaceSecondary);
        var hoverBg = BrushOf(accent ? "#DCEBFF" : "#E5E5EC");
        var fg = BrushOf(accent ? AccentBlue : InkSecondary);

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (!string.IsNullOrEmpty(glyph))
        {
            row.Children.Add(new TextBlock
            {
                Text = glyph,
                FontFamily = IconFont,
                FontSize = 11.5,
                Foreground = fg,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            });
        }
        row.Children.Add(new TextBlock
        {
            Text = text,
            FontFamily = UiFont,
            FontSize = 12,
            FontWeight = accent ? FontWeights.SemiBold : FontWeights.Medium,
            Foreground = fg,
            VerticalAlignment = VerticalAlignment.Center
        });

        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.Name = "PillSurface";
        borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
        borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        borderFactory.SetValue(UIElement.SnapsToDevicePixelsProperty, true);

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenterFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(presenterFactory);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = borderFactory };

        var btn = new Button
        {
            Content = row,
            Background = normalBg,
            Padding = new Thickness(9, 3.5, 9, 3.5),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            FocusVisualStyle = null,
            ToolTip = toolTip,
            Template = template
        };
        btn.MouseEnter += (_, _) => btn.Background = hoverBg;
        btn.MouseLeave += (_, _) => btn.Background = normalBg;
        return btn;
    }

    private static (UIElement Section, Action OpenComposer) BuildChecklistSection(
        TaskApi api,
        TaskRow item,
        bool editable,
        Func<Task> onChanged,
        Action<string>? onError)
    {
        var itemsStack = new StackPanel();
        var outer = new Border
        {
            Margin = new Thickness(30, 2, 8, 5),
            Padding = new Thickness(11, 2, 2, 2),
            BorderBrush = BrushOf(BorderCard),
            BorderThickness = new Thickness(1.5, 0, 0, 0),
            Child = itemsStack,
            Visibility = item.Checklist.Length > 0 ? Visibility.Visible : Visibility.Collapsed
        };

        var busy = false;

        foreach (var check in item.Checklist)
        {
            itemsStack.Children.Add(BuildChecklistItemRow(api, item, check, editable, () => busy, v => busy = v, onChanged, onError));
        }

        // 下部缩进的一小行清单说明填写区
        var composerRow = new DockPanel
        {
            Margin = new Thickness(0, 3, 0, 2),
            Visibility = Visibility.Collapsed
        };

        var bullet = new Border
        {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(4),
            BorderBrush = BrushOf(AccentBlue),
            BorderThickness = new Thickness(1.4),
            Background = BrushOf(SurfaceCanvas),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        DockPanel.SetDock(bullet, Dock.Left);
        composerRow.Children.Add(bullet);

        var cancelBtn = CreateMiniTextButton("取消", primary: false);
        cancelBtn.Margin = new Thickness(4, 0, 0, 0);
        DockPanel.SetDock(cancelBtn, Dock.Right);
        composerRow.Children.Add(cancelBtn);

        var submitBtn = CreateMiniTextButton("添加", primary: true);
        submitBtn.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(submitBtn, Dock.Right);
        composerRow.Children.Add(submitBtn);

        var inputHost = new Grid { VerticalAlignment = VerticalAlignment.Center };
        var inputBox = new TextBox
        {
            FontFamily = UiFont,
            FontSize = 13,
            MaxLength = 200,
            Padding = new Thickness(8, 4, 8, 4),
            Background = BrushOf(SurfaceCanvas),
            Foreground = BrushOf(InkPrimary),
            BorderBrush = BrushOf("#D2D2D7"),
            BorderThickness = new Thickness(1),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        var placeholder = new TextBlock
        {
            Text = "输入清单说明，按回车保存，Esc 取消…",
            FontFamily = UiFont,
            FontSize = 12.5,
            Foreground = BrushOf(InkTertiary),
            Margin = new Thickness(10, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        inputBox.TextChanged += (_, _) =>
            placeholder.Visibility = inputBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        inputHost.Children.Add(inputBox);
        inputHost.Children.Add(placeholder);
        composerRow.Children.Add(inputHost);
        itemsStack.Children.Add(composerRow);

        void CloseComposer()
        {
            inputBox.Clear();
            composerRow.Visibility = Visibility.Collapsed;
            if (item.Checklist.Length == 0)
                outer.Visibility = Visibility.Collapsed;
        }

        async Task SubmitAsync()
        {
            if (busy) return;
            var content = inputBox.Text.Trim();
            if (content.Length == 0)
            {
                inputBox.Focus();
                return;
            }
            busy = true;
            composerRow.IsEnabled = false;
            try
            {
                var updated = item.Checklist
                    .Select(c => new CheckRow { Id = c.Id, Content = c.Content, IsChecked = c.IsChecked })
                    .Append(new CheckRow { Id = null, Content = content, IsChecked = false })
                    .ToArray();
                await api.Send<TaskRow>(HttpMethod.Put, $"tasks/{item.Id}/checklist", new { items = updated }, item.Version);
                await onChanged();
            }
            catch (Exception ex)
            {
                onError?.Invoke(ex.Message);
            }
            finally
            {
                busy = false;
                composerRow.IsEnabled = true;
            }
        }

        submitBtn.Click += async (_, e) => { e.Handled = true; await SubmitAsync(); };
        cancelBtn.Click += (_, e) => { e.Handled = true; CloseComposer(); };
        inputBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await SubmitAsync();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CloseComposer();
            }
        };

        void OpenComposer()
        {
            if (!editable) return;
            outer.Visibility = Visibility.Visible;
            composerRow.Visibility = Visibility.Visible;
            inputBox.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                inputBox.Focus();
                inputBox.SelectAll();
            });
        }

        return (outer, OpenComposer);
    }

    private static UIElement BuildChecklistItemRow(
        TaskApi api,
        TaskRow task,
        CheckRow check,
        bool editable,
        Func<bool> isBusy,
        Action<bool> setBusy,
        Func<Task> onChanged,
        Action<string>? onError)
    {
        var row = new DockPanel
        {
            Margin = new Thickness(0, 2, 0, 2),
            Background = Brushes.Transparent
        };

        if (editable)
        {
            var removeBtn = CreateMiniTextButton("×", primary: false);
            removeBtn.Foreground = BrushOf(InkTertiary);
            removeBtn.Padding = new Thickness(6, 1, 6, 1);
            removeBtn.Opacity = 0;
            removeBtn.ToolTip = "移除该清单项";
            DockPanel.SetDock(removeBtn, Dock.Right);
            row.MouseEnter += (_, _) => removeBtn.Opacity = 1;
            row.MouseLeave += (_, _) => removeBtn.Opacity = 0;
            removeBtn.Click += async (_, e) =>
            {
                e.Handled = true;
                if (isBusy()) return;
                setBusy(true);
                try
                {
                    var remaining = task.Checklist
                        .Where(c => c.Id != check.Id)
                        .Select(c => new CheckRow { Id = c.Id, Content = c.Content, IsChecked = c.IsChecked })
                        .ToArray();
                    await api.Send<TaskRow>(HttpMethod.Put, $"tasks/{task.Id}/checklist", new { items = remaining }, task.Version);
                    await onChanged();
                }
                catch (Exception ex) { onError?.Invoke(ex.Message); }
                finally { setBusy(false); }
            };
            row.Children.Add(removeBtn);
        }

        var boxVisual = new Border
        {
            Width = 15,
            Height = 15,
            CornerRadius = new CornerRadius(4.5),
            Background = BrushOf(check.IsChecked ? AccentBlue : SurfaceCanvas),
            BorderBrush = BrushOf(check.IsChecked ? AccentBlue : "#C7C7CC"),
            BorderThickness = new Thickness(1.3),
            Child = check.IsChecked
                ? new TextBlock
                {
                    Text = "✓",
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -1, 0, 0)
                }
                : null
        };

        var toggleTemplate = new ControlTemplate(typeof(Button))
        {
            VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
        };
        var toggleBtn = new Button
        {
            Content = boxVisual,
            Template = toggleTemplate,
            Cursor = editable ? Cursors.Hand : Cursors.Arrow,
            IsEnabled = editable,
            FocusVisualStyle = null,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            ToolTip = check.IsChecked ? "标记为未核对" : "标记为已核对"
        };
        toggleBtn.Click += async (_, e) =>
        {
            e.Handled = true;
            if (!editable || isBusy()) return;
            setBusy(true);
            try
            {
                var updated = task.Checklist
                    .Select(c => new CheckRow
                    {
                        Id = c.Id,
                        Content = c.Content,
                        IsChecked = c.Id == check.Id ? !c.IsChecked : c.IsChecked
                    })
                    .ToArray();
                await api.Send<TaskRow>(HttpMethod.Put, $"tasks/{task.Id}/checklist", new { items = updated }, task.Version);
                await onChanged();
            }
            catch (Exception ex) { onError?.Invoke(ex.Message); }
            finally { setBusy(false); }
        };
        DockPanel.SetDock(toggleBtn, Dock.Left);
        row.Children.Add(toggleBtn);

        var text = new TextBlock
        {
            Text = check.Content,
            FontFamily = UiFont,
            FontSize = 13,
            Foreground = BrushOf(check.IsChecked ? InkTertiary : "#3A3A3C"),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        if (check.IsChecked) text.TextDecorations = TextDecorations.Strikethrough;
        row.Children.Add(text);

        return row;
    }

    private static Button CreateMiniTextButton(string caption, bool primary)
    {
        var normal = BrushOf(primary ? AccentBlue : SurfaceSecondary);
        var hover = BrushOf(primary ? AccentBlueHover : "#E5E5EC");
        var fg = primary ? Brushes.White : BrushOf(InkSecondary);

        var bd = new FrameworkElementFactory(typeof(Border));
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);

        var btn = new Button
        {
            Content = caption,
            FontFamily = UiFont,
            FontSize = 12,
            FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = fg,
            Background = normal,
            Padding = new Thickness(9, 3.5, 9, 3.5),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            FocusVisualStyle = null,
            Template = new ControlTemplate(typeof(Button)) { VisualTree = bd }
        };
        btn.MouseEnter += (_, _) => btn.Background = hover;
        btn.MouseLeave += (_, _) => btn.Background = normal;
        return btn;
    }

    private static void OpenTagWheelPopup(
        Button anchor,
        TaskApi api,
        TaskRow initialTask,
        TagRow[] initialLabels,
        Func<Task> onChanged,
        Action<string>? onError)
    {
        var currentTask = initialTask;
        var allLabels = initialLabels.ToList();
        var selectedIds = currentTask.Tags.ToHashSet();
        var wheelIndex = allLabels.FindIndex(l => selectedIds.Contains(l.Id));
        if (wheelIndex < 0) wheelIndex = 0;
        var dirty = false;
        var saving = false;

        var cardStack = new StackPanel();
        var card = new Border
        {
            Width = 238,
            Margin = new Thickness(10, 4, 10, 14),
            Background = BrushOf(SurfaceCanvas),
            BorderBrush = BrushOf(BorderCard),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12, 10, 12, 10),
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 18,
                ShadowDepth = 5,
                Direction = 270,
                Opacity = 0.12
            },
            Child = cardStack
        };

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            HorizontalOffset = -115,
            VerticalOffset = 2,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            Child = card
        };

        // Header
        var header = new DockPanel { Margin = new Thickness(2, 0, 2, 8) };
        var stepBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var upBtn = CreateMiniTextButton("▲", primary: false);
        var downBtn = CreateMiniTextButton("▼", primary: false);
        upBtn.Padding = downBtn.Padding = new Thickness(6, 1.5, 6, 1.5);
        upBtn.FontSize = downBtn.FontSize = 10;
        upBtn.Margin = new Thickness(0, 0, 4, 0);
        upBtn.ToolTip = "上一项（或向上滚动滚轮）";
        downBtn.ToolTip = "下一项（或向下滚动滚轮）";
        stepBar.Children.Add(upBtn);
        stepBar.Children.Add(downBtn);
        DockPanel.SetDock(stepBar, Dock.Right);
        header.Children.Add(stepBar);

        var titleStack = new StackPanel();
        titleStack.Children.Add(new TextBlock
        {
            Text = "选择标签",
            FontFamily = UiFont,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = BrushOf(InkPrimary)
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = "滚轮滑动定位 · 点击切换",
            FontFamily = UiFont,
            FontSize = 11,
            Foreground = BrushOf(InkTertiary)
        });
        header.Children.Add(titleStack);
        cardStack.Children.Add(header);

        // 5-Slot Drum Wheel Viewport
        const int slotCount = 5;
        const double slotHeight = 32;
        var wheelGrid = new Grid
        {
            Height = slotCount * slotHeight,
            ClipToBounds = true
        };
        for (int i = 0; i < slotCount; i++)
            wheelGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(slotHeight) });

        var centerLens = new Border
        {
            Background = BrushOf(AccentBlueSoft),
            BorderBrush = BrushOf(BorderLens),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Margin = new Thickness(4, 1, 4, 1),
            IsHitTestVisible = false
        };
        Grid.SetRow(centerLens, 2);
        wheelGrid.Children.Add(centerLens);

        var slotsLayer = new Grid();
        for (int i = 0; i < slotCount; i++)
            slotsLayer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(slotHeight) });
        Grid.SetRowSpan(slotsLayer, slotCount);
        wheelGrid.Children.Add(slotsLayer);

        var wheelFrame = new Border
        {
            Background = BrushOf(SurfaceWheel),
            BorderBrush = BrushOf("#ECECF1"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = wheelGrid
        };
        cardStack.Children.Add(wheelFrame);

        // Center Tag Quick Toggle Button
        var toggleCenterBtn = CreateMiniTextButton("选择标签", primary: true);
        toggleCenterBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
        toggleCenterBtn.Margin = new Thickness(0, 8, 0, 0);
        toggleCenterBtn.Padding = new Thickness(10, 5, 10, 5);
        cardStack.Children.Add(toggleCenterBtn);

        // Quick Add New Tag Footer
        var newTagPanel = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var createTagBtn = CreateMiniTextButton("新建", primary: false);
        createTagBtn.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(createTagBtn, Dock.Right);
        newTagPanel.Children.Add(createTagBtn);

        var newTagGrid = new Grid();
        var newTagBox = new TextBox
        {
            FontFamily = UiFont,
            FontSize = 12.5,
            MaxLength = 50,
            Padding = new Thickness(7, 3.5, 7, 3.5),
            Background = BrushOf(SurfaceSidebar),
            Foreground = BrushOf(InkPrimary),
            BorderBrush = BrushOf(BorderCard),
            BorderThickness = new Thickness(1)
        };
        var newTagHint = new TextBlock
        {
            Text = "＋ 新建标签并选中…",
            FontFamily = UiFont,
            FontSize = 12,
            Foreground = BrushOf(InkTertiary),
            Margin = new Thickness(9, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        newTagBox.TextChanged += (_, _) =>
            newTagHint.Visibility = newTagBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        newTagGrid.Children.Add(newTagBox);
        newTagGrid.Children.Add(newTagHint);
        newTagPanel.Children.Add(newTagGrid);
        cardStack.Children.Add(newTagPanel);

        var errorText = new TextBlock
        {
            FontFamily = UiFont,
            FontSize = 11.5,
            Foreground = BrushOf(AccentRed),
            Margin = new Thickness(2, 6, 2, 0),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };
        cardStack.Children.Add(errorText);

        void ShowPopupError(string msg)
        {
            errorText.Text = msg;
            errorText.Visibility = string.IsNullOrWhiteSpace(msg) ? Visibility.Collapsed : Visibility.Visible;
            onError?.Invoke(msg);
        }

        async Task ToggleTagAtAsync(int targetIndex)
        {
            if (saving || targetIndex < 0 || targetIndex >= allLabels.Count) return;
            saving = true;
            ShowPopupError("");
            try
            {
                var chosen = allLabels[targetIndex];
                var nextIds = selectedIds.Contains(chosen.Id)
                    ? selectedIds.Where(x => x != chosen.Id).ToArray()
                    : selectedIds.Append(chosen.Id).ToArray();
                currentTask = await api.Send<TaskRow>(
                    HttpMethod.Patch,
                    $"tasks/{currentTask.Id}",
                    new { tagIds = nextIds },
                    currentTask.Version);
                selectedIds = currentTask.Tags.ToHashSet();
                if (anchor.Content is StackPanel pillRow && pillRow.Children.OfType<TextBlock>().LastOrDefault() is { } pillLabel)
                    pillLabel.Text = selectedIds.Count > 0 ? $"标签 · {selectedIds.Count}" : "标签";
                dirty = true;
                RenderWheel();
            }
            catch (Exception ex)
            {
                ShowPopupError(ex.Message);
            }
            finally
            {
                saving = false;
            }
        }

        void RenderWheel()
        {
            slotsLayer.Children.Clear();
            upBtn.IsEnabled = allLabels.Count > 0 && wheelIndex > 0;
            downBtn.IsEnabled = allLabels.Count > 0 && wheelIndex < allLabels.Count - 1;

            if (allLabels.Count == 0)
            {
                centerLens.Visibility = Visibility.Collapsed;
                toggleCenterBtn.Visibility = Visibility.Collapsed;
                var empty = new TextBlock
                {
                    Text = "暂无标签，可在下方直接新建",
                    FontFamily = UiFont,
                    FontSize = 12.5,
                    Foreground = BrushOf(InkTertiary),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetRow(empty, 2);
                slotsLayer.Children.Add(empty);
                return;
            }

            wheelIndex = Math.Clamp(wheelIndex, 0, allLabels.Count - 1);
            centerLens.Visibility = Visibility.Visible;
            toggleCenterBtn.Visibility = Visibility.Visible;

            var activeTag = allLabels[wheelIndex];
            var activeSelected = selectedIds.Contains(activeTag.Id);
            toggleCenterBtn.Content = activeSelected
                ? $"✓ 已选「{activeTag.Name}」 · 点击移除"
                : $"＋ 选择「{activeTag.Name}」";

            for (int offset = -2; offset <= 2; offset++)
            {
                var idx = wheelIndex + offset;
                if (idx < 0 || idx >= allLabels.Count) continue;

                var tag = allLabels[idx];
                var isSelected = selectedIds.Contains(tag.Id);
                var abs = Math.Abs(offset);

                var slotDock = new DockPanel
                {
                    Margin = new Thickness(14, 0, 14, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (isSelected)
                {
                    var checkMark = new TextBlock
                    {
                        Text = "✓",
                        FontFamily = UiFont,
                        FontSize = offset == 0 ? 13.5 : 12,
                        FontWeight = FontWeights.Bold,
                        Foreground = BrushOf(AccentBlue),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(6, 0, 0, 0)
                    };
                    DockPanel.SetDock(checkMark, Dock.Right);
                    slotDock.Children.Add(checkMark);
                }

                slotDock.Children.Add(new TextBlock
                {
                    Text = tag.Name,
                    FontFamily = UiFont,
                    FontSize = abs == 0 ? 14 : abs == 1 ? 12.8 : 11.5,
                    FontWeight = abs == 0 ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = BrushOf(isSelected ? AccentBlue : abs == 0 ? InkPrimary : abs == 1 ? InkSecondary : InkTertiary),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });

                var hitTemplate = new ControlTemplate(typeof(Button))
                {
                    VisualTree = BuildTransparentHitSurface()
                };
                var slotBtn = new Button
                {
                    Content = slotDock,
                    Opacity = abs == 0 ? 1.0 : abs == 1 ? 0.68 : 0.36,
                    Cursor = Cursors.Hand,
                    FocusVisualStyle = null,
                    Template = hitTemplate
                };
                var capturedIndex = idx;
                slotBtn.Click += async (_, e) =>
                {
                    e.Handled = true;
                    wheelIndex = capturedIndex;
                    RenderWheel();
                    await ToggleTagAtAsync(capturedIndex);
                };

                Grid.SetRow(slotBtn, offset + 2);
                slotsLayer.Children.Add(slotBtn);
            }
        }

        void StepWheel(int delta)
        {
            if (allLabels.Count == 0) return;
            var next = Math.Clamp(wheelIndex + delta, 0, allLabels.Count - 1);
            if (next == wheelIndex) return;
            wheelIndex = next;
            RenderWheel();
        }

        upBtn.Click += (_, e) => { e.Handled = true; StepWheel(-1); };
        downBtn.Click += (_, e) => { e.Handled = true; StepWheel(1); };
        toggleCenterBtn.Click += async (_, e) => { e.Handled = true; await ToggleTagAtAsync(wheelIndex); };

        card.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            StepWheel(e.Delta < 0 ? 1 : -1);
        };

        async Task CreateAndSelectTagAsync()
        {
            if (saving) return;
            var raw = newTagBox.Text.Trim();
            if (raw.Length == 0)
            {
                newTagBox.Focus();
                return;
            }
            saving = true;
            ShowPopupError("");
            try
            {
                var existingIdx = allLabels.FindIndex(x => string.Equals(x.Name, raw, StringComparison.OrdinalIgnoreCase));
                if (existingIdx >= 0)
                {
                    wheelIndex = existingIdx;
                    newTagBox.Clear();
                    saving = false;
                    RenderWheel();
                    if (!selectedIds.Contains(allLabels[existingIdx].Id))
                        await ToggleTagAtAsync(existingIdx);
                    return;
                }
                var created = await api.Send<TagRow>(HttpMethod.Post, "tags", new { name = raw });
                allLabels.Add(created);
                allLabels.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
                wheelIndex = allLabels.FindIndex(x => x.Id == created.Id);
                newTagBox.Clear();
                dirty = true;
                saving = false;
                RenderWheel();
                await ToggleTagAtAsync(wheelIndex);
            }
            catch (Exception ex)
            {
                ShowPopupError(ex.Message);
            }
            finally
            {
                saving = false;
            }
        }

        createTagBtn.Click += async (_, e) => { e.Handled = true; await CreateAndSelectTagAsync(); };
        newTagBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await CreateAndSelectTagAsync();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                popup.IsOpen = false;
            }
        };

        card.PreviewKeyDown += async (_, e) =>
        {
            if (newTagBox.IsKeyboardFocusWithin) return;
            if (e.Key == Key.Up) { e.Handled = true; StepWheel(-1); }
            else if (e.Key == Key.Down) { e.Handled = true; StepWheel(1); }
            else if (e.Key == Key.Enter) { e.Handled = true; await ToggleTagAtAsync(wheelIndex); }
            else if (e.Key == Key.Escape) { e.Handled = true; popup.IsOpen = false; }
        };

        popup.Closed += async (_, _) =>
        {
            if (dirty) await onChanged();
        };

        RenderWheel();
        popup.IsOpen = true;
    }

    private static FrameworkElementFactory BuildTransparentHitSurface()
    {
        var bd = new FrameworkElementFactory(typeof(Border));
        bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        return bd;
    }
}
