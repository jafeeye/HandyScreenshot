using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using HandyScreenshot.Controls;
using HandyScreenshot.Properties;

namespace HandyScreenshot.Helpers
{
 public sealed class ToolbarLayoutEntry
 {
  public string Id { get; set; } = "";
  public bool Visible { get; set; } = true;
 }
 public sealed class ToolbarToolDefinition
 {
  public string Id { get; }
  public string Name { get; }
  public bool IsDivider => Id.StartsWith("divider:",StringComparison.Ordinal);
  public ToolbarToolDefinition(string id,string name){Id=id;Name=name;}
 }
 public sealed class CaptureToolbarLayout
 {
  public List<ToolbarLayoutEntry> Items { get; set; } = new();
  public static IReadOnlyList<ToolbarToolDefinition> Tools { get; } = new[]{
   new ToolbarToolDefinition("Select","選取"),new("Pen","畫筆"),new("Highlighter","螢光筆"),new("Shapes","形狀"),new("Lines","線條"),new("Text","文字"),new("Mosaic","馬賽克"),new("Eraser","橡皮擦"),new("Number","數字"),new("Emoji","Emoji"),new("Watermark","浮水印"),
   new("divider:UndoDivider","分隔線"),new("Undo","復原"),new("Redo","重做"),new("divider:RedoDivider","分隔線"),new("Pin","釘圖"),new("Ocr","文字辨識"),new("Gif","GIF 錄影"),new("Toolbox","工具箱"),new("divider:AppearanceDivider","分隔線"),new("CursorVisible","顯示游標"),new("DesktopIcons","桌面圖示"),new("TimestampWatermark","時間水印"),new("WindowsVersion","Windows 版本浮水印"),new("divider:ToolboxDivider","分隔線"),new("Explorer","Explorer"),new("AutoSave","自動儲存"),new("Copy","複製"),new("Save","儲存"),new("Cancel","取消")};
  public static CaptureToolbarLayout Default()=>new CaptureToolbarLayout{Items=Tools.Select(t=>new ToolbarLayoutEntry{Id=t.Id}).ToList()};
  public CaptureToolbarLayout Normalize()
  {
   var ids=Tools.Select(t=>t.Id).ToHashSet(StringComparer.Ordinal);var seen=new HashSet<string>(StringComparer.Ordinal);var result=new CaptureToolbarLayout();
   foreach(var entry in Items??new List<ToolbarLayoutEntry>())
    if(entry!=null&&ids.Contains(entry.Id)&&seen.Add(entry.Id))result.Items.Add(new ToolbarLayoutEntry{Id=entry.Id,Visible=entry.Visible});
   foreach(var tool in Tools)
   {
    if(!seen.Add(tool.Id))continue;
    var entry = new ToolbarLayoutEntry{Id=tool.Id};
    if(tool.Id=="WindowsVersion")result.Items.Insert(result.Items.FindIndex(item=>item.Id=="TimestampWatermark")+1,entry);
    else result.Items.Add(entry);
   }
   return result;
  }
  public static CaptureToolbarLayout FromJson(string? json)
  {
   if(string.IsNullOrWhiteSpace(json))return Default();
   try{return (JsonSerializer.Deserialize<CaptureToolbarLayout>(json)??Default()).Normalize();}catch(JsonException){return Default();}
  }
  public string ToJson()=>JsonSerializer.Serialize(Normalize());
  public static CaptureToolbarLayout Load()=>FromJson(Settings.Default.CaptureToolbarLayoutJson);
  public void ApplyToSettings()=>Settings.Default.CaptureToolbarLayoutJson=ToJson();
  private static readonly ConditionalWeakTable<Panel,Dictionary<string,UIElement>> Elements=new();
  public static string? KeyOf(UIElement element)
  {
   if(element is ContentControl control&&control.Content is ToolbarIcon icon)return icon.Kind;
   if(element is Border border&&!string.IsNullOrEmpty(border.Name))return "divider:"+border.Name;
   return null;
  }
  public void Apply(Panel panel)
  {
   var elements=Elements.GetValue(panel,p=>p.Children.Cast<UIElement>().Where(e=>KeyOf(e)!=null).ToDictionary(e=>KeyOf(e)!,e=>e,StringComparer.Ordinal));
   var other=panel.Children.Cast<UIElement>().Where(e=>KeyOf(e)==null).ToArray();
   panel.Children.Clear();
   foreach(var item in Normalize().Items)
    if(elements.TryGetValue(item.Id,out var element)){element.Visibility=item.Visible?Visibility.Visible:Visibility.Collapsed;panel.Children.Add(element);}
   foreach(var element in other)panel.Children.Add(element);
  }
 }
}
