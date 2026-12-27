using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Markup;
using System.IO;
using Microsoft.Win32;
using System.Linq;
using Path=System.IO.Path;
using Brush=System.Windows.Media.Brush;

[assembly:System.Reflection.AssemblyTitle("逐火指针")]
[assembly:System.Reflection.AssemblyDescription("翁法罗斯 · 黄金裔桌面指针")]
[assembly:System.Reflection.AssemblyProduct("逐火指针")]
[assembly:System.Reflection.AssemblyVersion("1.0.7.0")]
[assembly:System.Reflection.AssemblyFileVersion("1.0.7.0")]

partial class Studio:Window {
    const int W=1140,H=794;
    readonly Theme theme;
    readonly Settings settings;
    readonly Canvas page=new Canvas{Width=W,Height=H};
    readonly Brush ink=B("#10172B"),paper=B("#F7F4EC"),gold=B("#F7D797"),muted=B("#ACBAD5"),line=B("#35445F"),tile=B("#1B2741"),panel=B("#18243C");
    readonly Brush[] accent=SetInfo.Accent.Select(hex=>B("#"+hex)).ToArray();
    readonly Border[] tabs=new Border[SetInfo.Id.Length],tiles=new Border[16],scales=new Border[3],lights=new Border[3];
    readonly Image[] pictures=new Image[16];
    readonly TextBlock[] names=new TextBlock[SetInfo.Id.Length],labels=new TextBlock[16],sizeTexts=new TextBlock[3];
    readonly Button[] trials=new Button[16];
    readonly int[] options=SetInfo.Options;
    int hero=SetInfo.Team,pose,chosen=48,live=-1,liveSize,light;
    double dpi=1;
    Button restore,apply;
    Border scene;
    Image large;
    TextBlock caption,subtitle,status,heading;
    readonly Border[] toneBoxes=new Border[4];
    readonly TextBlock[] toneLabels=new TextBlock[4];
    readonly Button[] toneButtons=new Button[4];
    int tone,liveTone,tempTone;
    Brush landscape;
    static Brush B(string hex){var b=(Brush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
    static T Add<T>(Canvas parent,T c,double x,double y,double w,double h) where T:FrameworkElement {
        c.Width=w;c.Height=h;Canvas.SetLeft(c,x);Canvas.SetTop(c,y);parent.Children.Add(c);return c;
    }
    TextBlock Text(Canvas p,string text,double x,double y,double w,double h,double px,Brush brush,bool bold=false,bool center=false){
        var t=new TextBlock{Text=text,FontSize=px,Foreground=brush,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
            TextAlignment=center?TextAlignment.Center:TextAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
            IsHitTestVisible=false};
        Add(p,new Border{Child=t,IsHitTestVisible=false},x,y,w,h);return t;
    }
    Border Round(Canvas p,double x,double y,double w,double h,Brush bg,Brush stroke,double r,double thickness=1){
        return Add(p,new Border{CornerRadius=new CornerRadius(r),Background=bg,BorderBrush=stroke,BorderThickness=new Thickness(thickness)},x,y,w,h);
    }
    Image Pic(Canvas p,BitmapSource source,double x,double y,double n){
        var im=Add(p,new Image{Source=source,IsHitTestVisible=false},x,y,n,n);
        RenderOptions.SetBitmapScalingMode(im,BitmapScalingMode.HighQuality);return im;
    }
    readonly ControlTemplate template=(ControlTemplate)XamlReader.Parse(
       "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='Transparent'><ContentPresenter/></Border></ControlTemplate>");
    Button Hit(Canvas p,string name,double x,double y,double w,double h,Action click,Border feedback=null){
        var b=Add(p,new Button{Template=template,Cursor=Cursors.Hand,Focusable=true,Background=Brushes.Transparent},x,y,w,h);
        AutomationProperties.SetName(b,name);b.Click+=(s,e)=>click();
        if(feedback!=null){
            b.MouseEnter+=(s,e)=>feedback.Opacity=.83;
            b.MouseLeave+=(s,e)=>feedback.Opacity=1;
            b.IsEnabledChanged+=(s,e)=>feedback.Opacity=b.IsEnabled?1:.42;
        }
        return b;
    }
    Button ActionButton(string title,int x,int y,int w,int h,Brush bg,Brush fg,Action callback){
        var box=Round(page,x,y,w,h,bg,bg==gold?bg:line,h>40?11:8);
        var label=Text(page,title,x,y-1,w,h,h>40?17:14,fg,true,true);
        var b=Hit(page,title,x,y,w,h,callback,box);
        b.IsEnabledChanged+=(s,e)=>label.Opacity=b.IsEnabled?1:.45;
        return b;
    }

    public Studio(Theme data,Settings environment=null){
        settings=environment??new Settings();
        theme=data;Title="逐火指针  ·  黄金裔   v1.0.7";Background=ink;
        FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
        var area=SystemParameters.WorkArea;
        double fit=Math.Min(1,Math.Min((area.Width-32)/(W+16),(area.Height-38)/(H+42)));
        Width=(W+16)*fit;Height=(H+42)*fit;
        MinWidth=Math.Min(Width,800);MinHeight=Math.Min(Height,558);
        Content=new Viewbox{Child=page,Stretch=Stretch.Uniform};
        page.Background=new LinearGradientBrush(Color.FromRgb(22,34,62),Color.FromRgb(12,18,35),65);
        live=settings.Current(out liveSize,out liveTone);
        if(live>=0){hero=live;chosen=liveSize;tone=liveTone;}
        else if(settings.CanRestore){
            int priorSize;int prior=settings.EarlierSelection(out priorSize);
            if(prior>=0){hero=prior;chosen=priorSize;}
        }
        Header();Characters();Board();Side();SelectHero(hero);SetLight(0);
        SourceInitialized+=(s,e)=>{
            var source=PresentationSource.FromVisual(this);
            if(source!=null&&source.CompositionTarget!=null)dpi=source.CompositionTarget.TransformToDevice.M11;
            UpdateCursors();
        };
        var monitor=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
        monitor.Tick+=(s,e)=>{
            if(reopen!=null&&reopen.WaitOne(0))ShowStudio();
            CheckDesktopSize();
        };
        Loaded+=(s,e)=>{if(IsVisible){CheckDesktopSize();monitor.Start();}};
        Closing+=(s,e)=>{
            if(!settings.HasTemporary){
                if(!quitting&&IsVisible&&keepSize.IsChecked==true){
                    try{
                        if(settings.ShouldKeepSize()){
                            HideToTray();
                            e.Cancel=true;
                        }
                    }catch(Exception ex){
                        if(tray!=null)tray.Visible=false;
                        e.Cancel=true;
                        keepSize.IsChecked=false;
                        status.Text="无法启用托盘，请再次关闭窗口";
                        status.ToolTip=ex.Message;
                    }
                }
                return;
            }
            try{RestoreSession();}
            catch(Exception ex){
                e.Cancel=MessageBox.Show(this,ex.Message+"\n\n仍要关闭吗？未恢复的指针可在 Windows 鼠标属性中重选。",
                    "恢复原指针",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes;
            }
        };
        Closed+=(s,e)=>{
            monitor.Stop();
            if(tray!=null){tray.Visible=false;tray.Dispose();trayMenu.Dispose();trayIcon.Dispose();}
        };
    }
    int temporary=-1,tempSize;
    CheckBox keepSize;
    System.Windows.Forms.NotifyIcon tray;
    System.Windows.Forms.ContextMenuStrip trayMenu;
    System.Drawing.Icon trayIcon;
    bool quitting;
    int inactiveTicks;
    System.Threading.EventWaitHandle reopen;
    void HideToTray(){
        if(tray==null){
            trayIcon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
            trayMenu=new System.Windows.Forms.ContextMenuStrip();
            trayMenu.Items.Add("打开逐火指针",null,(s,e)=>Dispatcher.BeginInvoke(new Action(ShowStudio)));
            trayMenu.Items.Add("退出并停止保持大小",null,(s,e)=>Dispatcher.BeginInvoke(new Action(ExitStudio)));
            tray=new System.Windows.Forms.NotifyIcon{Icon=trayIcon,ContextMenuStrip=trayMenu,Text="逐火指针 · 正在保持指针大小"};
            tray.DoubleClick+=(s,e)=>Dispatcher.BeginInvoke(new Action(ShowStudio));
        }
        inactiveTicks=0;
        tray.Visible=true;
        Hide();
    }
    void ShowStudio(){
        if(quitting)return;
        if(tray!=null)tray.Visible=false;
        if(!IsVisible)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Activate();
    }
    void ExitStudio(){quitting=true;Close();}

    void CheckDesktopSize(){
        if(temporary>=0)return;
        try{
            int size,activeTone;
            int active=settings.Current(out size,out activeTone);
            if(active!=live||size!=liveSize||activeTone!=liveTone){
                liveTone=activeTone;
                live=active;
                liveSize=size;
                UpdateStatus();
            }
            if(!IsVisible&&tray!=null&&tray.Visible){
                // Scheme switches can briefly expose mixed paths during a write.
                if(live<0||liveSize<=32||!settings.CanRestore||!settings.SizeMatches(liveSize)){
                    if(++inactiveTicks>=4)ExitStudio();
                    return;
                }
                inactiveTicks=0;
            }
            if(live>=0&&settings.RepairSize(live,liveSize))UpdateStatus();
        }catch(Exception ex){
            if(!(ex is IOException || ex is UnauthorizedAccessException ||
                ex is System.ComponentModel.Win32Exception || ex is System.Xml.XmlException ||
                ex is InvalidDataException || ex is System.Security.SecurityException))throw;
            apply.IsEnabled=true;
            status.Text="无法自动恢复大小，请重新应用指针";
        }
    }

    void Star(double x,double y,double r,Brush brush){
        var shape=new Polygon{Fill=brush,Points=new PointCollection{
            new Point(r,0),new Point(1.27*r,.73*r),new Point(2*r,r),new Point(1.27*r,1.27*r),
            new Point(r,2*r),new Point(.73*r,1.27*r),new Point(0,r),new Point(.73*r,.73*r)}};
        Add(page,shape,x-r,y-r,2*r,2*r);
    }
    void Header(){
        Add(page,new Ellipse{Stroke=gold,StrokeThickness=1.7,RenderTransformOrigin=new Point(.5,.5),
            RenderTransform=new RotateTransform(-37)},30,23,42,33);
        Star(51,40,24,gold);Star(51,40,11,ink);Star(69,21,5,paper);
        Text(page,"逐火指针",87,13,141,51,29,paper,true);
        Round(page,227,29,1,23,line,line,0,0);
        Text(page,"崩坏：星穹铁道  ·  黄金裔",246,21,285,38,15,gold);
        keepSize=Add(page,new CheckBox{
            Content="关窗后保持大小",IsChecked=true,Foreground=muted,FontSize=13,
            VerticalContentAlignment=VerticalAlignment.Center,
            ToolTip="使用中号或大号时，关闭窗口后在系统托盘保持指针大小。右键托盘图标可彻底退出。"
        },691,24,152,32);
        ActionButton("导出指针包",852,21,122,38,tile,paper,Export);
        restore=ActionButton("恢复原指针",986,21,122,38,tile,paper,()=>Change(-1));
    }
    void Characters(){
        Round(page,26,81,1088,111,B("#62101A30"),line,14);
        for(int k=0;k<SetInfo.Id.Length;k++){
            int j=k,x=32+k*77;
            tabs[k]=Round(page,x,87,75,99,Brushes.Transparent,Brushes.Transparent,10);
            if(k==SetInfo.Team){
                Pic(page,theme.Portrait(1),x+2,99,41);
                Pic(page,theme.Portrait(2),x+33,99,41);
                Pic(page,theme.Portrait(0),x+14,108,48);
            }else Pic(page,theme.Portrait(k),x+9,94,57);
            names[k]=Text(page,SetInfo.Name[k],x,152,75,29,k==12?12:13,paper,true,true);
            var b=Hit(page,SetInfo.Name[k],x,87,75,99,()=>SelectHero(j));
            b.MouseEnter+=(s,e)=>tabs[j].BorderBrush=accent[j];
            b.MouseLeave+=(s,e)=>tabs[j].BorderBrush=hero==j?gold:Brushes.Transparent;
            b.ToolTip=k==SetInfo.Team?"十三位角色各司其职":SetInfo.Name[k]+"  ·  16 种专属表情";
        }
    }
    void Board(){
        Star(40,226,8,gold);
        heading=Text(page,"",60,203,319,44,20,paper,true);
        Text(page,"将鼠标移到任意格子试用",381,205,283,43,13,muted).TextAlignment=TextAlignment.Right;
        for(int i=0;i<16;i++){
            int j=i,x=32+i%4*161,y=255+i/4*130;
            tiles[i]=Round(page,x,y,150,119,tile,line,12);
            pictures[i]=Pic(page,theme.Art(hero,i),x+36,y+7,78);
            labels[i]=Text(page,SetInfo.Label[i],x,y+85,150,28,14,paper,false,true);
            var b=trials[i]=Hit(page,SetInfo.Label[i],x,y,150,119,()=>ShowPose(j));
            b.MouseEnter+=(s,e)=>ShowPose(j);b.GotKeyboardFocus+=(s,e)=>ShowPose(j);
        }
    }
    void Side(){
        const int x=689,w=419;
        Round(page,x,213,w,551,panel,line,15);
        landscape=new ImageBrush(theme.Sky){Stretch=Stretch.UniformToFill};
        scene=Round(page,x+1,214,w-2,300,landscape,Brushes.Transparent,14,0);
        scene.CornerRadius=new CornerRadius(14,14,0,0);
        large=Pic(page,theme.Art(hero,0),x+128,326,162);
        Round(page,x+311,473,91,30,B("#CB10172B"),B("#66596884"),15);
        var background=new Brush[]{B("#5578AC"),B("#F5F2EC"),B("#0C0F17")};
        for(int z=0;z<3;z++){
            int j=z,xx=x+321+z*26;
            lights[z]=Round(page,xx,479,18,18,background[z],muted,10,1);
            if(z==0)Star(xx+9,488,6,gold);
            var swatch=Hit(page,new[]{"星空背景","浅色背景","深色背景"}[z],xx-4,475,26,26,()=>SetLight(j));
            swatch.ToolTip=AutomationProperties.GetName(swatch);
        }
        caption=Text(page,"",x+3,522,w-6,38,21,paper,true,true);
        subtitle=Text(page,"",x,559,w,24,13,gold,false,true);
        Round(page,x+24,594,w-48,1,line,line,0,0);
        Text(page,"指针大小",x+24,601,92,34,14,paper,true);
        for(int z=0;z<3;z++){
            int j=z,xx=x+111+96*z;
            scales[z]=Round(page,xx,602,90,33,ink,line,8);
            sizeTexts[z]=Text(page,SetInfo.ScaleNames[z],xx,601,90,33,14,paper,true,true);
            var button=Hit(page,SetInfo.ScaleNames[z]+"号指针",xx,602,90,33,()=>ChooseSize(options[j]),scales[z]);
            button.ToolTip="基准尺寸 "+options[z]+" 像素，会随 Windows 缩放";
        }
        Text(page,"指针明暗",x+24,645,92,34,14,paper,true);
        for(int z=0;z<4;z++){
            int j=z,xx=x+111+72*z;
            toneBoxes[z]=Round(page,xx,646,66,33,ink,line,8);
            toneLabels[z]=Text(page,PointerTone.Labels[z],xx,645,66,33,13,paper,true,true);
            var button=toneButtons[z]=Hit(page,PointerTone.Labels[z]+"指针",xx,646,66,33,()=>ChooseTone(j),toneBoxes[z]);
            button.ToolTip="悬停试色，只调跟随鼠标的角色和符号。已启用的方案点击后立即更新。";
        }
        apply=ActionButton("应用到桌面",x+24,692,w-48,45,gold,ink,()=>Change(hero));
        status=Text(page,"",x-4,738,w+8,23,12,muted,false,true);
    }
    void SetLight(int n){
        light=n;
        Canvas.SetTop(large,n==0?334:282);
        scene.Background=n==0?(Brush)landscape:n==1?B("#F5F2EC"):B("#0C0F17");
        for(int i=0;i<3;i++){
            lights[i].BorderThickness=new Thickness(i==light?2:1);
            lights[i].BorderBrush=i==light?gold:muted;
        }
    }
    void ShowPose(int id){
        pose=id;
        for(int i=0;i<16;i++){
            tiles[i].Background=i==pose?B("#303954"):tile;
            tiles[i].BorderBrush=i==pose?gold:line;
            tiles[i].BorderThickness=new Thickness(i==pose?1.8:1);
            labels[i].Foreground=i==pose?gold:paper;
        }
        large.Source=pictures[pose].Source;scene.Cursor=trials[pose].Cursor;
        int who=SetInfo.Owner(hero,pose);
        caption.Text=SetInfo.Name[who]+"  ·  "+SetInfo.Caption(hero,pose);
        subtitle.Text=SetInfo.Label[pose]+"     /     "+(pose+1).ToString("00")+"  /  16";
        subtitle.Foreground=accent[who];
    }
    void SelectHero(int k){
        hero=k;
        heading.Text=SetInfo.Name[k]+"   /   指针状态";
        for(int i=0;i<SetInfo.Id.Length;i++){
            tabs[i].BorderBrush=i==k?gold:Brushes.Transparent;
            tabs[i].Background=i==k?B("#323950"):Brushes.Transparent;
            names[i].Foreground=i==k?gold:paper;
        }
        for(int i=0;i<16;i++){
            pictures[i].Source=theme.Art(k,i);
            AutomationProperties.SetName(trials[i],SetInfo.Label[i]+" "+SetInfo.Name[SetInfo.Owner(k,i)]+" "+SetInfo.Caption(k,i));
        }
        UpdateCursors();ShowPose(pose);UpdateStatus();
    }
    void ChooseSize(int size){
        chosen=size;live=settings.Current(out liveSize,out liveTone);
        UpdateCursors();UpdateStatus();
        if(temporary>=0){if(temporary==hero)UseTemporary();}else if(live==hero)Change(hero);
    }
    void ChooseTone(int value){
        tone=value;
        ChooseSize(chosen);
    }
    void UpdateCursors(){
        int px=Math.Min(256,(int)Math.Round(chosen*dpi));
        double scale=chosen==32?.66:chosen==48?.86:1;
        large.RenderTransformOrigin=new Point(.5,.5);
        large.RenderTransform=new ScaleTransform(scale,scale);
        for(int i=0;i<16;i++)trials[i].Cursor=theme.Get(hero,i,px,tone);
        scene.Cursor=trials[pose].Cursor;
        for(int i=0;i<3;i++){
            scales[i].Background=options[i]==chosen?B("#393C49"):ink;
            scales[i].BorderBrush=options[i]==chosen?gold:line;
            sizeTexts[i].Foreground=options[i]==chosen?gold:muted;
        }
        for(int i=0;i<toneButtons.Length;i++){
            toneButtons[i].Cursor=theme.Get(hero,0,px,i);
            toneBoxes[i].Background=tone==i?B("#393C49"):ink;
            toneBoxes[i].BorderBrush=tone==i?gold:line;
            toneLabels[i].Foreground=tone==i?gold:muted;
        }
        Mouse.UpdateCursor();
    }
    void UpdateStatus(){
        restore.IsEnabled=temporary>=0||settings.CanRestore;
        if(temporary>=0){
            apply.IsEnabled=hero!=temporary||chosen!=tempSize||tone!=tempTone;
            status.Text="临时使用  ·  "+SetInfo.Name[temporary]+"  ·  退出窗口时恢复";
            return;
        }
        apply.IsEnabled=live!=hero||chosen!=liveSize||tone!=liveTone||!settings.SizeMatches(chosen);
        status.Text=apply.IsEnabled?"悬停试色，仅调整跟随鼠标的指针":"桌面正在使用  ·  "+SetInfo.Name[live]+"  ·  "+SetInfo.ScaleNames[Array.IndexOf(options,liveSize)]+"  ·  "+PointerTone.Labels[liveTone];
    }
    void RestoreSession(){
        try{settings.ResetTemporary();}
        catch(IOException){settings.ResetTemporary();}
    }
    void EndTemporary(){
        RestoreSession();temporary=-1;
        live=settings.Current(out liveSize,out liveTone);UpdateStatus();
        status.Text="已结束临时使用，恢复了之前的指针";
    }
    void UseTemporary(){
        try{settings.Temporary(theme,hero,chosen,tone);temporary=hero;tempSize=chosen;tempTone=tone;UpdateStatus();}
        catch(Exception e){
            temporary=settings.HasTemporary?hero:-1;
            UpdateStatus();
            MessageBox.Show(this,e.Message+"\n请尝试导出指针包，再从 Windows 鼠标属性中选用。","临时使用失败");
        }
    }
    void Change(int k){
        try{
            if(temporary>=0){if(k<0)EndTemporary();else UseTemporary();return;}
            settings.Change(k,chosen,tone);
            live=settings.Current(out liveSize,out liveTone);UpdateStatus();
            if(k<0)status.Text="已恢复原设置，保留了其他程序更换的指针";
        }catch(Settings.AccessDenied e){
            if(k<0){MessageBox.Show(this,e.Message+"\n请关闭窗口，从开始菜单或文件资源管理器重新打开逐火指针后恢复。备份已保留。","未能恢复");return;}
            if(MessageBox.Show(this,e.Message+"\n\n要仅本次使用所选指针吗？不会写入注册表，关闭窗口或点击“恢复原指针”时还原启用前的指针。\n\n要保存设置，请从开始菜单或文件资源管理器重新打开本程序。","仅本次使用",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)UseTemporary();
        }catch(Exception e){
            if(k<0)MessageBox.Show(this,e.Message,"未能恢复原指针",MessageBoxButton.OK,MessageBoxImage.Warning);
            else MessageBox.Show(this,e.Message+"\n也可以导出指针包，在 Windows 鼠标属性中选用。","未能更换指针",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
    }
    void Export(){
        var file=new SaveFileDialog{FileName="逐火指针-黄金裔全套.zip",Filter="ZIP 文件|*.zip"};
        if(file.ShowDialog(this)!=true)return;
        try{
            using(var output=File.Create(file.FileName))Theme.Export(output,tone);
            status.Text="已导出全部方案  ·  "+PointerTone.Labels[tone];
        }catch(Exception e){MessageBox.Show(this,e.Message,"导出失败");}
    }
    void Snapshot(string name){
        page.Measure(new Size(W,H));page.Arrange(new Rect(0,0,W,H));page.UpdateLayout();
        var capture=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);capture.Render(page);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(capture));
        using(var f=File.Create("build/"+name+".png"))png.Save(f);
    }
    void Preview(){
        new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
        for(int i=0;i<SetInfo.Id.Length;i++){
            chosen=48;SelectHero(i);
            for(int j=0;j<16;j++){
                trials[j].RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent});
                if(pose!=j||scene.Cursor==null||!caption.Text.Contains(SetInfo.Caption(i,j)))throw new Exception("Hover failed");
            }
            ShowPose(new[]{0,3,0,7,10,12,14,8,11,8,11,2,0,0}[i]);
            Snapshot("preview-"+SetInfo.Id[i]);
        }
        for(int i=0;i<3;i++){chosen=options[i];SetLight(i);UpdateCursors();Snapshot("preview-"+chosen);}
    }
    [STAThread]public static int Main(string[] args){
        if(args.Length==1&&args[0]=="--restore-on-uninstall"){
            try{new Settings().Uninstall();return 0;}catch{return 1;}
        }
        if(args.Length==2&&args[0]=="--tone"){
            int selected;
            if(!int.TryParse(args[1],out selected)||selected<0||selected>=PointerTone.Labels.Length)return 2;
            try{new Settings().ChangeActiveTone(selected);return 0;}
            catch(Settings.AccessDenied){return 5;}
            catch(Exception){return 1;}
        }
        if(args.Length==1&&args[0]=="--check-access"){
            try{new Settings().CheckAccess();return 0;}
            catch(Settings.AccessDenied){return 5;}
            catch(Exception){return 1;}
        }
        bool qa=args.Contains("--preview");
        try{
            using(var data=new Theme()){
                var app=new Application();
                if(qa){new Studio(data).Preview();return 0;}
                bool first;
                using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
                    @"Local\ChrysosCursors.ShowStudio.107",out first)){
                    if(!first){wake.Set();return 0;}
                    var view=new Studio(data){reopen=wake};
                    app.SessionEnding+=(s,e)=>view.quitting=true;
                    app.Run(view);
                }
            }
            return 0;
        }catch(Exception e){
            if(qa)File.WriteAllText("build/error.txt",e.ToString());
            else MessageBox.Show(e.Message,"逐火指针",MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }
}
