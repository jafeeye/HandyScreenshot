using System;
using System.Threading.Tasks;
using System.Globalization;
using System.IO;
using System.Windows.Controls.Primitives;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HandyScreenshot.Common;
using HandyScreenshot.Controls;
using HandyScreenshot.Helpers;
using HandyScreenshot.ViewModels;
using Microsoft.Win32;

namespace HandyScreenshot.Views
{
 public partial class MainWindow
 {
  private bool _editing;
  private bool _saving;
  private bool _timestampDefaultApplied, _timestampDefaultQueued;
  private Button? _selectedNumberButton;
  private Button? _selectedEmojiButton;
  private ScreenshotState? _observedState;
  public MainWindow(){InitializeComponent();BuildEmojiPalette();BuildAnnotationOptions();_selectionShapeReady=true;CaptureToolbarLayout.Load().Apply(MainToolRow);TimestampWatermarkButton.IsChecked=TimestampWatermarkPreference.IsEnabled;AnnotationBoard.WatermarksChanged+=(_,_)=>TimestampWatermarkButton.IsChecked=AnnotationBoard.HasTimestampWatermark;AnnotationBoard.WatermarksChanged+=(_,_)=>UpdateVersionStampMargin();Loaded+=OnLoaded;PreviewKeyDown+=OnKeyDown;}
  internal bool CanReuseCaptureWindow => !_editing && !_saving;
  internal void BeginCapture(MainWindowViewModel vm)
  {
   _timestampDefaultApplied=false;_timestampDefaultQueued=false;_editing=false;_saving=false;
   HideSecondaryRows();CaptureToolbarLayout.Load().Apply(MainToolRow);
   DataContext=vm;
   if(IsLoaded)AttachCaptureState();
  }
  internal void ApplyCaptureToolbarLayout(){HideSecondaryRows();CaptureToolbarLayout.Load().Apply(MainToolRow);if(DataContext is MainWindowViewModel)RefreshSelection();}
  private MainWindowViewModel Vm=>(MainWindowViewModel)DataContext;
  internal bool OwnsEditorInput(int x, int y)
  {
   if (TextConversionTool.IsMenuOpen) return true;
   if (KeyboardStateWindow.OwnsInput(x,y)) return true;
   if (RulerWindow.OwnsInput(x, y) || FloatingToolboxWindow.OwnsInput(x, y) || ClockWindow.OwnsInput(x, y) || CountdownWindow.OwnsInput(x, y)) return true;
   if (NumberModeBox.IsDropDownOpen) return true;
   if (WatermarkTypeBox.IsDropDownOpen || WatermarkLayoutBox.IsDropDownOpen || WatermarkAngleBox.IsDropDownOpen || WatermarkSizeBox.IsDropDownOpen || EmojiSizeBox.IsDropDownOpen || TextFontBox.IsDropDownOpen || TextSizeBox.IsDropDownOpen) return true;
   if (_editing || _saving) return true;
   if (!IsVisible || !Toolbar.IsVisible || Vm.State.Mode != ScreenshotMode.Fixed) return false;
   return new Rect(Toolbar.RenderSize).Contains(Toolbar.PointFromScreen(new Point(x, y))) || (SelectionShapeControls.IsVisible&&new Rect(SelectionShapeControls.RenderSize).Contains(SelectionShapeControls.PointFromScreen(new Point(x,y))));
  }
  private void OnLoaded(object s, RoutedEventArgs e)
  {
   AttachCaptureState();
  }
  private void CaptureState_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
  { if (args.PropertyName == nameof(ScreenshotState.Mode) && _observedState != null) RefreshSelection(); }
  private void AttachCaptureState()
  {
   if (DataContext is not MainWindowViewModel vm || ReferenceEquals(_observedState, vm.State)) return;
   DetachCaptureState();
   _observedState = vm.State;
   _observedState.ScreenshotRect.RectChanged += RectChanged;
   _observedState.PropertyChanged += CaptureState_PropertyChanged;
   RefreshSelection();
  }
  private void DetachCaptureState()
  {
   if (_observedState == null) return;
   _observedState.ScreenshotRect.RectChanged -= RectChanged;
   _observedState.PropertyChanged -= CaptureState_PropertyChanged;
   _observedState = null;
  }
  private void RefreshSelection()
  {
   var rect = Vm.State.ScreenshotRect;
   RectChanged(rect.X, rect.Y, rect.Width, rect.Height);
  }
  private void RectChanged(int x, int y, int width, int height) => Dispatcher.Invoke(() =>
  {
   var monitor = Vm.MonitorInfo.PhysicalScreenRect;
   var belongsHere = x + width / 2 >= monitor.X && x + width / 2 < monitor.X + monitor.Width
    && y + height / 2 >= monitor.Y && y + height / 2 < monitor.Y + monitor.Height;
   var show = width > 2 && height > 2 && belongsHere;
   SizeBadge.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
   Toolbar.Visibility = show && Vm.State.Mode == ScreenshotMode.Fixed ? Visibility.Visible : Visibility.Collapsed;
   SelectionShapeControls.Visibility=Toolbar.Visibility;
   if(!show || Vm.State.Mode!=ScreenshotMode.Fixed){RoundedCornerMask.Visibility=Visibility.Collapsed;RoundedSelectionOutline.Visibility=Visibility.Collapsed;}
   if (!show) return;

   var position = PointFromScreen(new Point(x, y));
   var displayWidth = width * Vm.MonitorInfo.ScaleX;
   var displayHeight = height * Vm.MonitorInfo.ScaleY;
   SizeText.Text = $"{width} × {height}";
   Canvas.SetLeft(SizeBadge, Math.Max(4, position.X));
   Canvas.SetTop(SizeBadge, Math.Max(4, position.Y - 30));
   Toolbar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
   var toolbarX = Math.Max(4, Math.Min(ActualWidth - Toolbar.DesiredSize.Width - 4,
    position.X + displayWidth - Toolbar.DesiredSize.Width));
   var toolbarY = position.Y + displayHeight + 8;
   if (toolbarY + Toolbar.DesiredSize.Height > ActualHeight)
    toolbarY = Math.Max(4, position.Y - Toolbar.DesiredSize.Height - 8);
   Canvas.SetLeft(Toolbar, toolbarX);
   Canvas.SetTop(Toolbar, toolbarY);
   PositionSelectionShapeControls(position,displayWidth,displayHeight,width,height);
   if (_editing) PositionEditor(position, displayWidth, displayHeight);
   if(Vm.State.Mode==ScreenshotMode.Fixed && TimestampWatermarkPreference.IsEnabled && !_timestampDefaultApplied && !_timestampDefaultQueued)
   {
    _timestampDefaultQueued=true;
    Dispatcher.BeginInvoke(new Action(()=>
    {
     _timestampDefaultQueued=false;
     if(!IsLoaded || !Toolbar.IsVisible || Vm.State.Mode!=ScreenshotMode.Fixed || _timestampDefaultApplied)return;
     _timestampDefaultApplied=true;
     if(TimestampWatermarkPreference.IsEnabled && !AnnotationBoard.HasTimestampWatermark)ApplyTimestampWatermark();
    }),System.Windows.Threading.DispatcherPriority.Loaded);
   }
  });
  private void EnsureEditing()
  {
   if (_editing) return;
   var crop = CropSelection(false);
   _editing = true;
   ScreenshotHelper.BeginEditing(this);
   Magnifier.Visibility = Visibility.Collapsed;
   SelectionImage.Source = crop;
   AnnotationBoard.SourceImage = crop;
   EditHost.Visibility = Visibility.Visible;
   var r = Vm.State.ScreenshotRect;
   PositionEditor(PointFromScreen(new Point(r.X, r.Y)), r.Width * Vm.MonitorInfo.ScaleX, r.Height * Vm.MonitorInfo.ScaleY);
  }
  internal void RefreshCaptureBackground(BitmapSource? raw = null)
  {
   Vm.RefreshBackground(raw);
   if(_editing)
   {
    var crop=CropSelection(false);SelectionImage.Source=crop;AnnotationBoard.UpdateSourceImage(crop);
   }
  }
  internal void ReleaseCaptureImages(bool reusable = false)
  {
   SelectionImage.Source = null;
   AnnotationBoard.SourceImage = null;
   AnnotationBoard.EmojiSource = null;
   AnnotationBoard.ClearForCaptureReuse();
   DetachCaptureState();
   DataContext = null;
   if (reusable)
   {
    Toolbar.Visibility=Visibility.Collapsed;SizeBadge.Visibility=Visibility.Collapsed;SelectionShapeControls.Visibility=Visibility.Collapsed;
    EditHost.Visibility=Visibility.Collapsed;
    return;
   }
   ClipBox.ReleaseCaptureResources();
   BindingOperations.ClearAllBindings(ClipBox);
   Loaded -= OnLoaded;
  }
  private void ShowCursor_Click(object s,RoutedEventArgs e)
  {
   var previous=CaptureAppearance.Current.ShowCursor;
   try
   {
    CaptureAppearance.Current.ShowCursor=ShowCursorButton.IsChecked==true;
    ScreenshotHelper.RefreshCursorVisibility();
   }
   catch(Exception ex)
   {
    CaptureAppearance.Current.ShowCursor=previous;ScreenshotHelper.RefreshCursorVisibility();
    ShowCursorButton.SetCurrentValue(ToggleButton.IsCheckedProperty,previous);
    MessageBox.Show(this,"無法更新游標："+ex.Message,"顯示游標",MessageBoxButton.OK,MessageBoxImage.Warning);
   }
  }
  private async void HideDesktopIcons_Click(object s,RoutedEventArgs e)
  {
   Toolbar.IsEnabled=false;
   try { DesktopIcons.SetHidden(HideDesktopIconsButton.IsChecked==true); await ScreenshotHelper.RefreshCaptureBackgroundsAsync(); }
   catch(Exception ex)
   {
    if(DesktopIcons.TryGetHidden(out var hidden))CaptureAppearance.Current.DesktopIconsHidden=hidden;
    HideDesktopIconsButton.SetCurrentValue(ToggleButton.IsCheckedProperty,CaptureAppearance.Current.DesktopIconsHidden);
    MessageBox.Show(this,"無法更新桌面圖示："+ex.Message,"桌面圖示",MessageBoxButton.OK,MessageBoxImage.Warning);
   }
   finally { Toolbar.IsEnabled=true; }
  }
  private void PositionEditor(Point p,double w,double h){Canvas.SetLeft(EditHost,p.X);Canvas.SetTop(EditHost,p.Y);EditHost.Width=w;EditHost.Height=h;AnnotationBoard.Width=w;AnnotationBoard.Height=h;UpdateRoundedPreview(p,w,h);}
  private BitmapSource CropSelection(bool annotations)
  {
   var selected = Vm.State.ScreenshotRect;
   var monitor = Vm.MonitorInfo.PhysicalScreenRect;
   var x = Math.Max(0, selected.X - monitor.X);
   var y = Math.Max(0, selected.Y - monitor.Y);
   var width = Math.Min(selected.Width, Vm.Background.PixelWidth - x);
   var height = Math.Min(selected.Height, Vm.Background.PixelHeight - y);
   if (width <= 0 || height <= 0) throw new InvalidOperationException("選取範圍不在目前螢幕內。");

   // CroppedBitmap keeps a reference to the complete monitor bitmap. That is
   // expensive for pinned images: pinning a small region could retain an entire
   // 4K screen. Materialize the crop so a pin owns only its selected pixels.
   var croppedView = new CroppedBitmap(Vm.Background, new Int32Rect(x, y, width, height));
   var crop = new WriteableBitmap(croppedView);
   crop.Freeze();
   BitmapSource output=crop;
   if (annotations && _editing && (AnnotationBoard.Children.Count > 0 || WindowsStamp.Visibility == Visibility.Visible))
   {
    EditHost.UpdateLayout();
    output=ImageCompositionHelper.Composite(crop, ExportLayers);
   }
   return annotations ? RoundedImageHelper.Apply(output,CornerRadiusSlider.Value) : output;
  }
  private void UpdateVersionStampMargin()
  {
   WindowsStamp.Margin = new Thickness(6, 2, 6, AnnotationBoard.HasTimestampWatermark ? Math.Min(EditHost.ActualHeight * .45, 38) : 6);
  }
  private void WindowsVersion_Click(object sender, RoutedEventArgs e)
  {
   if (WindowsVersionButton.IsChecked == true)
   {
    EnsureEditing();
    WindowsStampText.Text = WindowsVersionInfo.Label;
    UpdateVersionStampMargin();
    WindowsStamp.Visibility = Visibility.Visible;
   }
   else WindowsStamp.Visibility = Visibility.Collapsed;
  }
  private void Tool_Click(object s,RoutedEventArgs e)
  {
   EnsureEditing();
   if (s is Button b && Enum.TryParse((string)b.Tag, out AnnotationTool tool))
   {
    AnnotationBoard.Tool = tool;
    _selectedNumberButton?.ClearValue(Control.BackgroundProperty);
    _selectedNumberButton = null;
    NumberToolButton.ClearValue(Control.BackgroundProperty);
    _selectedEmojiButton?.ClearValue(Control.BackgroundProperty);
    _selectedEmojiButton = null;
    SyncAnnotationOptions();
    if (tool == AnnotationTool.Select) { AnnotationBoard.ClearSelection(); ToggleSecondaryRow(SelectToolRow, SelectToolButton); }
    else if (tool == AnnotationTool.Pen) ToggleSecondaryRow(PenToolRow, PenToolButton);
    else if (tool == AnnotationTool.Highlighter) ToggleSecondaryRow(HighlighterToolRow, HighlighterToolButton);
    else if (tool == AnnotationTool.Mosaic) ToggleSecondaryRow(MosaicToolRow, MosaicToolButton);
    else if (tool == AnnotationTool.Text) ToggleSecondaryRow(TextToolRow, TextToolButton);
    else { HideSecondaryRows(); RefreshSelection(); }
   }
  }
  private void NumberTool_Click(object s, RoutedEventArgs e)
  {
   ActivateDrawingGroup(AnnotationTool.NumberMarker);
   RefreshNumberOptions();
   ToggleSecondaryRow(NumberToolRow, NumberToolButton);
  }
  private void HideSecondaryRows(FrameworkElement? keep = null)
  {
   foreach (var pair in new[] { (Row: (FrameworkElement)NumberToolRow, Button: NumberToolButton),
    (Row: (FrameworkElement)ToolboxRow, Button: ToolboxButton), (Row: (FrameworkElement)EmojiToolRow, Button: EmojiToolButton),
    (Row: (FrameworkElement)WatermarkToolRow, Button: WatermarkToolButton),
    (Row: (FrameworkElement)HighlighterToolRow, Button: HighlighterToolButton),
    (Row: (FrameworkElement)MosaicToolRow, Button: MosaicToolButton),
    (Row: (FrameworkElement)TextToolRow, Button: TextToolButton),
    (Row: (FrameworkElement)PenToolRow, Button: PenToolButton),
    (Row: (FrameworkElement)ShapeToolRow, Button: ShapeToolButton),
    (Row: (FrameworkElement)LineToolRow, Button: LineToolButton),
    (Row: (FrameworkElement)SelectToolRow, Button: SelectToolButton) })
   {
    if (pair.Row == keep) continue;
    pair.Row.Visibility = Visibility.Collapsed;
    pair.Button.ClearValue(Control.BackgroundProperty);
   }
  }
  private void ToggleSecondaryRow(FrameworkElement row, Button button)
  {
   var expand = row.Visibility != Visibility.Visible;
   HideSecondaryRows();
   if (expand) { row.Visibility = Visibility.Visible; button.Background = new SolidColorBrush(Color.FromRgb(45, 140, 255)); }
   RefreshSelection();
  }
  private void SetToolboxExpanded(bool expanded)
  {
   if (expanded) HideSecondaryRows(ToolboxRow);
   ToolboxRow.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
   if (expanded) ToolboxButton.Background = new SolidColorBrush(Color.FromRgb(45, 140, 255));
   else ToolboxButton.ClearValue(Control.BackgroundProperty);
   System.Windows.Automation.AutomationProperties.SetHelpText(ToolboxButton, expanded ? "工具箱已展開" : "工具箱已收合");
  }
  private void Toolbox_Click(object s, RoutedEventArgs e)
  {
   ToggleSecondaryRow(ToolboxRow, ToolboxButton);
  }
  internal ReadOnlyRect ToolboxRegion { get { var r=Vm.State.ScreenshotRect; return new ReadOnlyRect(r.X,r.Y,r.Width,r.Height); } }
  internal bool IsToolboxSelectionOwner => Toolbar.IsVisible;
  internal BitmapSource GetToolboxImage() => CropSelection(false);
  internal void RestoreToolboxRow() { SetToolboxExpanded(true); RefreshSelection(); }
  private void FloatToolbox_Click(object s, RoutedEventArgs e)
  {
   var anchor=Toolbar.PointToScreen(new Point());
   FloatingToolboxWindow.ShowToolbox(this,anchor);
   HideSecondaryRows(); RefreshSelection();
  }
  private void EmojiTool_Click(object s, RoutedEventArgs e) => ToggleSecondaryRow(EmojiToolRow, EmojiToolButton);
  private void WatermarkTool_Click(object s, RoutedEventArgs e) => ToggleSecondaryRow(WatermarkToolRow, WatermarkToolButton);
  private void BuildEmojiPalette()
  {
   foreach (var emoji in EmojiCatalog.Items)
   {
    var button = new Button { Style = (Style)FindResource("ToolButton"), Width = 32, Height = 32,
     Tag = emoji, ToolTip = emoji.Name, Content = new Image { Source = emoji.Image, Width = 23, Height = 23 } };
    System.Windows.Automation.AutomationProperties.SetName(button, "Emoji：" + emoji.Name);
    button.Click += Emoji_Click;
    EmojiPalettePanel.Children.Add(button);
   }
  }
  private double EmojiPixelSize => double.Parse((string)((ComboBoxItem)EmojiSizeBox.SelectedItem).Content, CultureInfo.InvariantCulture);
  private void Emoji_Click(object s, RoutedEventArgs e)
  {
   if (s is not Button button || button.Tag is not EmojiStamp emoji) return;
   EnsureEditing();
   AnnotationBoard.EmojiSource = emoji.Image;
   AnnotationBoard.EmojiName = emoji.Name;
   AnnotationBoard.EmojiSize = EmojiPixelSize * Vm.MonitorInfo.ScaleX;
   AnnotationBoard.Tool = AnnotationTool.Emoji;
   _selectedNumberButton?.ClearValue(Control.BackgroundProperty); _selectedNumberButton = null;
   _selectedEmojiButton?.ClearValue(Control.BackgroundProperty); _selectedEmojiButton = button;
   button.Background = new SolidColorBrush(Color.FromRgb(45, 140, 255));
  }
  private void EmojiSize_Changed(object s, SelectionChangedEventArgs e)
  {
   if (DataContext is MainWindowViewModel vm) AnnotationBoard.EmojiSize = EmojiPixelSize * vm.MonitorInfo.ScaleX;
  }
  private void ApplyWatermark_Click(object s, RoutedEventArgs e)
  {
   var timestamp = WatermarkTypeBox.SelectedIndex == 1;
   var bgInfo = WatermarkTypeBox.SelectedIndex == 2;
   if (!timestamp && !bgInfo && string.IsNullOrWhiteSpace(WatermarkTextBox.Text)) { WatermarkStatusText.Text = "請輸入文字"; return; }
   EnsureEditing();
   EditHost.UpdateLayout();
   var angle = double.Parse((string)((ComboBoxItem)WatermarkAngleBox.SelectedItem).Tag, CultureInfo.InvariantCulture);
   var size = double.Parse((string)((ComboBoxItem)WatermarkSizeBox.SelectedItem).Content, CultureInfo.InvariantCulture);
   var text = timestamp ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time")).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : bgInfo ? BgInfoWatermarkInfo.CreateText() : WatermarkTextBox.Text;
   var layout = timestamp ? WatermarkLayout.BottomRight : bgInfo ? WatermarkLayout.InfoBottomRight : WatermarkLayoutBox.SelectedIndex == 2 ? WatermarkLayout.RepeatDense : WatermarkLayoutBox.SelectedIndex == 1 ? WatermarkLayout.Repeat : WatermarkLayout.Center;
   AnnotationBoard.SetWatermark(text, angle, size * Vm.MonitorInfo.ScaleX, WatermarkOpacitySlider.Value / 100, layout);
   AnnotationBoard.Tool = AnnotationTool.None;
   _selectedNumberButton?.ClearValue(Control.BackgroundProperty); _selectedNumberButton = null;
   _selectedEmojiButton?.ClearValue(Control.BackgroundProperty); _selectedEmojiButton = null;
   WatermarkStatusText.Text = "已套用，可復原";
  }
  private void TimestampWatermark_Click(object s,RoutedEventArgs e)
  {
   _timestampDefaultApplied=true;
   try
   {
    var enabled=TimestampWatermarkButton.IsChecked==true;
    TimestampWatermarkPreference.SetEnabled(enabled);
    if(enabled)ApplyTimestampWatermark();else AnnotationBoard.RemoveTimestampWatermark();
   }
   catch(Exception ex)
   {
    TimestampWatermarkButton.IsChecked=AnnotationBoard.HasTimestampWatermark;
    MessageBox.Show(this,"無法儲存時間水印設定："+ex.Message,"時間水印",MessageBoxButton.OK,MessageBoxImage.Warning);
   }
  }
  private void ApplyTimestampWatermark()
  {
   EnsureEditing();EditHost.UpdateLayout();
   var text=TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time")).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
   var size=double.Parse((string)((ComboBoxItem)WatermarkSizeBox.SelectedItem).Content,CultureInfo.InvariantCulture);
   AnnotationBoard.SetWatermark(text,0,size*Vm.MonitorInfo.ScaleX,WatermarkOpacitySlider.Value/100,WatermarkLayout.BottomRight);
  }
  private void RemoveWatermark_Click(object s, RoutedEventArgs e)
  {
   if(WatermarkTypeBox.SelectedIndex==1)AnnotationBoard.RemoveTimestampWatermark();else AnnotationBoard.RemoveSimpleWatermark();
   WatermarkStatusText.Text = "已移除，可復原";
  }
  private void WatermarkType_Changed(object s, SelectionChangedEventArgs e)
  {
   if (!_annotationControlsReady) return;
   var timestamp = WatermarkTypeBox.SelectedIndex == 1;
   var bgInfo = WatermarkTypeBox.SelectedIndex == 2;
   WatermarkTextBox.Visibility = timestamp || bgInfo ? Visibility.Collapsed : Visibility.Visible;
   TimestampHint.Visibility = timestamp ? Visibility.Visible : Visibility.Collapsed;
   BgInfoHint.Visibility = bgInfo ? Visibility.Visible : Visibility.Collapsed;
   WatermarkLayoutBox.Visibility = bgInfo ? Visibility.Collapsed : Visibility.Visible;
   WatermarkAngleBox.Visibility = bgInfo ? Visibility.Collapsed : Visibility.Visible;
   WatermarkLayoutBox.IsEnabled = !timestamp && !bgInfo; WatermarkAngleBox.IsEnabled = !timestamp && !bgInfo;
   WatermarkStatusText.Text = "";
  }
  private void Number_Click(object s, RoutedEventArgs e)
  {
   if (s is not Button button || !int.TryParse(button.Tag as string, out var number) || number < 1 || number > 9) return;
   EnsureEditing();
   AnnotationBoard.MarkerNumber = number;
   NumberStartBox.Text = number.ToString(CultureInfo.InvariantCulture);
   _committedNumberStart = number;
   AnnotationBoard.Tool = AnnotationTool.NumberMarker;
   _selectedEmojiButton?.ClearValue(Control.BackgroundProperty); _selectedEmojiButton = null;
   _selectedNumberButton?.ClearValue(Control.BackgroundProperty);
   _selectedNumberButton = button;
   button.Background = new SolidColorBrush(Color.FromRgb(45, 140, 255));
   NumberToolButton.Background = button.Background;
   RefreshNumberOptions();
  }
  private void Undo_Click(object s,RoutedEventArgs e)=>AnnotationBoard.Undo(); private void Redo_Click(object s,RoutedEventArgs e)=>AnnotationBoard.Redo();
  private Task CompleteCaptureAsync(Action<BitmapSource> complete) => CompleteCaptureCoreAsync(bitmap => { complete(bitmap); return Task.CompletedTask; });
  private async Task CompleteCaptureCoreAsync(Func<BitmapSource, Task> complete)
  {
   if (_saving) return;
   _saving = true; Toolbar.IsEnabled = false; Cursor = Cursors.Wait;
   string? savedPath = null;
   try
   {
    AnnotationBoard.ClearSelection();
    var bitmap = CropSelection(true);
    var path = ScreenshotHelper.ExplorerCaptureFolder is string folder ? await ExplorerIntegration.SaveCaptureToFolderAsync(bitmap,folder) : AutoSavePreference.Current.IsEnabled ? await ExplorerIntegration.SaveCaptureAsync(bitmap) : null;
    savedPath = path;
    await complete(bitmap);
    if (path != null) (Application.Current as App)?.NotifySaved(path);
   }
   catch (ClipboardWriteException) { MessageBox.Show(this, "圖片已產生，但重試後仍無法複製到剪貼簿。\n截圖已保留，請再按一次複製，或按儲存。" + (savedPath != null ? "\n圖片已儲存至：" + savedPath : ""), "圖片複製失敗", MessageBoxButton.OK, MessageBoxImage.Warning); }
   catch (Exception ex) { MessageBox.Show(this, "完成截圖失敗：" + ex.Message, "截圖", MessageBoxButton.OK, MessageBoxImage.Warning); }
   finally { _saving = false; Toolbar.IsEnabled = true; ClearValue(CursorProperty); }
  }
  private async void Copy_Click(object s, RoutedEventArgs e) => await CompleteCaptureCoreAsync(async bitmap =>
  {
   await ClipboardService.CopyImageAsync(bitmap);
   ScreenshotHelper.EndCapture();
  });
  private void Finish_Click(object s, RoutedEventArgs e) => Copy_Click(s, e);
  private async void Save_Click(object s, RoutedEventArgs e)
  {
   if (_saving) return;
   if (AutoSavePreference.Current.IsEnabled || ScreenshotHelper.ExplorerCaptureFolder!=null)
   {
    await CompleteCaptureAsync(_ => ScreenshotHelper.EndCapture());
    return;
   }
   var dialog = ImageSaveService.CreateDialog();
   if (dialog.ShowDialog(this) != true) return;
   _saving = true; Toolbar.IsEnabled = false; Cursor = Cursors.Wait;
   try { await ImageSaveService.SaveAsync(CropSelection(true), dialog.FileName); ScreenshotHelper.EndCapture(); }
   catch (Exception ex) { MessageBox.Show(this, "儲存失敗：" + ex.Message, "圖片儲存", MessageBoxButton.OK, MessageBoxImage.Warning); }
   finally { _saving = false; Toolbar.IsEnabled = true; ClearValue(CursorProperty); }
  }
  private async void Pin_Click(object s,RoutedEventArgs e)
  {
   var rect = Vm.State.ScreenshotRect;
   await CompleteCaptureCoreAsync(bitmap =>
   {
    ScreenshotHelper.EndCapture();
    MemoryProbe.Record("pin-before-gdi", bitmapBytes: (long)bitmap.PixelWidth * bitmap.PixelHeight * 4);
    var pin = new GdiPinForm(bitmap, rect.X, rect.Y);
    pin.Show();
    MemoryProbe.Record("pin-gdi-shown", bitmapBytes: (long)bitmap.PixelWidth * bitmap.PixelHeight * 4);
    var pinImageBytes = (long)bitmap.PixelWidth * bitmap.PixelHeight * 4;
    var settledTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    settledTimer.Tick += (_, _) =>
    {
     settledTimer.Stop();
     MemoryProbe.Record("pin-gdi-settled", bitmapBytes: pinImageBytes);
    };
    settledTimer.Start();
    return Task.CompletedTask;
   });
  }
  private void Cancel_Click(object s,RoutedEventArgs e)=>ScreenshotHelper.EndCapture();
  private void DeleteObject_Click(object s, RoutedEventArgs e) => AnnotationBoard.DeleteSelected();
  private void Ruler_Click(object s, RoutedEventArgs e)
  {
   var r = Vm.State.ScreenshotRect;
   RulerWindow.ShowRuler(new ReadOnlyRect(r.X, r.Y, r.Width, r.Height));
  }
  private void Explorer_Click(object s, RoutedEventArgs e) => ExplorerIntegration.Show();
  private void QrCode_Click(object s, RoutedEventArgs e)
  {
   if (_saving) return;
   var resume = false;
   try
   {
    var window = new QrCodeWindow(CropSelection(false));
    resume = ScreenshotHelper.SuspendCapture();
    window.Closed += (_, _) => { if (resume) ScreenshotHelper.ResumeCapture(); if (IsVisible) Activate(); };
    window.Show();
   }
   catch (Exception ex) { if (resume) ScreenshotHelper.ResumeCapture(); MessageBox.Show(this, "無法開啟 QR Code 辨識：" + ex.Message, "QR Code", MessageBoxButton.OK, MessageBoxImage.Warning); }
  }
  private void MagnifierTool_Click(object s, RoutedEventArgs e) => StartScreenInspector(false);
  private void ColorPicker_Click(object s, RoutedEventArgs e) => StartScreenInspector(true);
  private void ClockTool_Click(object s, RoutedEventArgs e) => ClockWindow.ShowClock(Toolbar.PointToScreen(new Point()));
  private void CountdownTool_Click(object s, RoutedEventArgs e) => CountdownWindow.ShowCountdown(Toolbar.PointToScreen(new Point(Toolbar.ActualWidth / 2, 0)));
  private void TextConversion_Click(object s, RoutedEventArgs e) => TextConversionTool.ShowMenu((Button)s, AnnotationBoard);
  private async void ScreenAnnotation_Click(object s,RoutedEventArgs e) => await FlowInkLauncher.LaunchAsync(this);
  private void Whiteboard_Click(object s,RoutedEventArgs e)=>WhiteboardWindow.ShowWhiteboard();
  private void PaperNote_Click(object sender, RoutedEventArgs e) => DesktopNotes.Open();
  private void KeyboardState_Click(object s,RoutedEventArgs e)=>KeyboardStateWindow.Toggle(Toolbar.PointToScreen(new Point()));
  private void StartScreenInspector(bool colorPicker)
  {
   if (_saving) return;
   try { ScreenInspectorSession.Start(this, colorPicker); }
   catch (Exception ex) { MessageBox.Show(this, "無法開啟螢幕工具：" + ex.Message, "工具箱", MessageBoxButton.OK, MessageBoxImage.Warning); }
  }
  private void AutoSave_Click(object s, RoutedEventArgs e)
  {
   if (_saving) return;
   try { AutoSavePreference.Current.SetEnabled(AutoSaveButton.IsChecked == true); }
   catch (Exception ex)
   {
    AutoSaveButton.SetCurrentValue(ToggleButton.IsCheckedProperty, AutoSavePreference.Current.IsEnabled);
    MessageBox.Show(this, "無法儲存自動儲存設定：" + ex.Message, "自動儲存", MessageBoxButton.OK, MessageBoxImage.Warning);
   }
  }
  private void Gif_Click(object s, RoutedEventArgs e)
  {
   if (GifRecorderWindow.Current != null) { GifRecorderWindow.Current.Activate(); return; }
   var r = Vm.State.ScreenshotRect;
   var region = new ReadOnlyRect(r.X, r.Y, r.Width, r.Height);
   try
   {
    var recorder = new GifRecorderWindow(region);
    ScreenshotHelper.EndCapture();
    recorder.Show();
   }
   catch (Exception ex)
   {
    MessageBox.Show("無法啟動 GIF 錄影：" + ex.Message, "GIF 錄影", MessageBoxButton.OK, MessageBoxImage.Warning);
   }
  }
  private void Ocr_Click(object s, RoutedEventArgs e)
  {
   try
   {
    var bitmap = CropSelection(true);
    var resultWindow = new OcrWindow(bitmap);
    ScreenshotHelper.EndCapture();
    resultWindow.Show();
   }
   catch (Exception ex)
   {
    MessageBox.Show(this, "無法擷取辨識範圍：" + ex.Message, "文字辨識", MessageBoxButton.OK, MessageBoxImage.Warning);
   }
  }
  private void OnKeyDown(object s,KeyEventArgs e)
  {
   if(_saving){e.Handled=true;return;}
   if (e.Handled) return;
   if (Keyboard.FocusedElement is TextBoxBase)
   {
    if (e.Key == Key.Enter && PenWidthBox.IsKeyboardFocusWithin)
    {
     CommitPenWidth(); Keyboard.ClearFocus(); e.Handled = true; return;
    }
    if(e.Key==Key.Enter&&CornerRadiusBox.IsKeyboardFocusWithin){CornerRadiusBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();Keyboard.ClearFocus();e.Handled=true;}
    else if (e.Key == Key.Enter && WatermarkTextBox.IsKeyboardFocusWithin) { ApplyWatermark_Click(s,e); e.Handled=true; }
    else if (e.Key == Key.Escape) { Keyboard.ClearFocus(); e.Handled=true; }
    return;
   }
   if (TextFontBox.IsDropDownOpen || TextSizeBox.IsDropDownOpen || TextFontBox.IsKeyboardFocusWithin || TextSizeBox.IsKeyboardFocusWithin) return;
   if (NumberModeBox.IsDropDownOpen || NumberModeBox.IsKeyboardFocusWithin) return;
   if (WatermarkLayoutBox.IsDropDownOpen || WatermarkLayoutBox.IsKeyboardFocusWithin) return;
   if (WatermarkTypeBox.IsDropDownOpen || WatermarkAngleBox.IsDropDownOpen || WatermarkSizeBox.IsDropDownOpen || EmojiSizeBox.IsDropDownOpen
    || WatermarkTypeBox.IsKeyboardFocusWithin || WatermarkAngleBox.IsKeyboardFocusWithin || WatermarkSizeBox.IsKeyboardFocusWithin || EmojiSizeBox.IsKeyboardFocusWithin) return;
   if(e.Key==Key.Delete && AnnotationBoard.Tool == AnnotationTool.Select) { AnnotationBoard.DeleteSelected(); e.Handled=true; }
   else if(e.Key==Key.Escape)ScreenshotHelper.EndCapture();
   else if(e.Key==Key.Z&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control))AnnotationBoard.Undo();
   else if(e.Key==Key.Y&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control))AnnotationBoard.Redo();
   else if(e.Key==Key.Enter){if(ScreenshotHelper.ExplorerCaptureFolder!=null)Save_Click(s,e);else Copy_Click(s,e);}
  }
 }
}
