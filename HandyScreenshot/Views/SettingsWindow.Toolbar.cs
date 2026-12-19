using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using HandyScreenshot.Controls;
using HandyScreenshot.Helpers;

namespace HandyScreenshot.Views
{
 public partial class SettingsWindow
 {
  private const string ToolbarDragFormat="HandyScreenshot.ToolbarItem";
  private List<ToolbarLayoutEntry> _toolbarDraft=new();
  private Point _toolbarDragStart;
  private string? _toolbarDragId;
  private bool _suppressToolbarClick;
  private void InitializeToolbarEditor(){_toolbarDraft=SelectedToolbarLayout.Normalize().Items;RebuildToolbarPreview();}
  private CaptureToolbarLayout ReadToolbarLayout()=>new CaptureToolbarLayout{Items=_toolbarDraft.Select(x=>new ToolbarLayoutEntry{Id=x.Id,Visible=x.Visible}).ToList()}.Normalize();
  private void RebuildToolbarPreview()
  {
   VisibleToolsPanel.Children.Clear();HiddenToolsPanel.Children.Clear();
   foreach(var item in _toolbarDraft)
   {
    var definition=CaptureToolbarLayout.Tools.First(t=>t.Id==item.Id);
    var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
    if(definition.IsDivider)content.Children.Add(new Border{Width=1,Height=22,Background=Brushes.Gray,Margin=new Thickness(8,0,8,0)});
    else content.Children.Add(new ToolbarIcon{Kind=definition.Id,Foreground=new SolidColorBrush(Color.FromRgb(48,50,55)),HorizontalAlignment=HorizontalAlignment.Center,Width=22,Height=22});
    content.Children.Add(new TextBlock{Text=definition.Name,FontSize=10,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,5,0,0),TextWrapping=TextWrapping.NoWrap});
    var button=new Button{Tag=item,Content=content,Width=58,Height=58,Margin=new Thickness(3),Padding=new Thickness(3),Background=Brushes.White,BorderBrush=new SolidColorBrush(Color.FromRgb(218,220,224)),BorderThickness=new Thickness(1),Cursor=Cursors.Hand,ToolTip=definition.Name+"：拖曳排序，點一下"+(item.Visible?"隱藏":"顯示")};
    System.Windows.Automation.AutomationProperties.SetName(button,definition.Name+(item.Visible?"，顯示中":"，已隱藏"));
    button.Click+=ToolbarItem_Click;button.PreviewMouseLeftButtonDown+=ToolbarItem_Down;button.PreviewMouseMove+=ToolbarItem_Move;
    (item.Visible?VisibleToolsPanel:HiddenToolsPanel).Children.Add(button);
   }
   if(VisibleToolsPanel.Children.Count==0)VisibleToolsPanel.Children.Add(new TextBlock{Text="把工具拖到這裡即可顯示",Foreground=Brushes.Gray,Margin=new Thickness(10,16,10,16),IsHitTestVisible=false});
   if(HiddenToolsPanel.Children.Count==0)HiddenToolsPanel.Children.Add(new TextBlock{Text="關閉的工具會顯示在這裡，也可直接拖入隱藏",Foreground=Brushes.Gray,Margin=new Thickness(10,16,10,16),IsHitTestVisible=false});
   ToolbarStatusText.Text=$"顯示 {_toolbarDraft.Count(x=>x.Visible)} 項 · 隱藏 {_toolbarDraft.Count(x=>!x.Visible)} 項";
  }
  private void ToolbarItem_Click(object s,RoutedEventArgs e)
  {
   if(_suppressToolbarClick || s is not Button button || button.Tag is not ToolbarLayoutEntry entry)return;
   entry.Visible=!entry.Visible;RebuildToolbarPreview();
  }
  private void ToolbarItem_Down(object s,MouseButtonEventArgs e)
  {
   if(s is Button button&&button.Tag is ToolbarLayoutEntry entry){_toolbarDragStart=e.GetPosition(this);_toolbarDragId=entry.Id;}
  }
  private void ToolbarItem_Move(object s,MouseEventArgs e)
  {
   if(e.LeftButton!=MouseButtonState.Pressed||_toolbarDragId==null||s is not Button button)return;
   var delta=e.GetPosition(this)-_toolbarDragStart;
   if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   _suppressToolbarClick=true;var id=_toolbarDragId;_toolbarDragId=null;
   try{DragDrop.DoDragDrop(button,new DataObject(ToolbarDragFormat,id),DragDropEffects.Move);}
   finally{Dispatcher.BeginInvoke(new Action(()=>_suppressToolbarClick=false),DispatcherPriority.Background);}
  }
  private void Toolbar_DragOver(object s,DragEventArgs e){e.Effects=e.Data.GetDataPresent(ToolbarDragFormat)?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;}
  private void MoveToolbarItem(string id,string? targetId,bool visible,bool after)
  {
   var item=_toolbarDraft.FirstOrDefault(x=>x.Id==id);if(item==null||targetId==id)return;
   _toolbarDraft.Remove(item);item.Visible=visible;
   var target=_toolbarDraft.FindIndex(x=>x.Id==targetId);
   var index=target>=0?target+(after?1:0):_toolbarDraft.FindLastIndex(x=>x.Visible==visible)+1;
   _toolbarDraft.Insert(Math.Clamp(index,0,_toolbarDraft.Count),item);RebuildToolbarPreview();
  }
  private void Toolbar_Drop(object s,DragEventArgs e)
  {
   if(s is not WrapPanel panel || e.Data.GetData(ToolbarDragFormat) is not string id)return;
   var origin=e.OriginalSource as DependencyObject;Button? card=null;
   for(var node=origin;node!=null&&node!=panel;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))
    if(node is Button button&&button.Tag is ToolbarLayoutEntry){card=button;break;}
   var target=card?.Tag as ToolbarLayoutEntry;
   MoveToolbarItem(id,target?.Id,(string)panel.Tag=="visible",card!=null&&e.GetPosition(card).X>card.ActualWidth/2);
   e.Handled=true;
  }
  private void ResetToolbar_Click(object s,RoutedEventArgs e){_toolbarDraft=CaptureToolbarLayout.Default().Items;RebuildToolbarPreview();}
 }
}
