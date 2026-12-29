using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        // Refresh only when the page advances its displayed clock. The tray has
        // no independent timer that can drift after a pause, sleep or skip.
        int remaining=-1, progress;
        bool completed;
        void ResetClock() {
            remaining=-1;
            completed=false;
            progress=0;
        }
        bool ReadClock(string command) {
            if(command=="clock:none" || command=="clock:done") {
                ResetClock();
                completed=command=="clock:done";
                return true;
            }
            if(command.Length>18 || !command.StartsWith("clock:",StringComparison.Ordinal))return false;
            var parts=command.Split(':');
            if(parts.Length!=3 ||
               !int.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out int seconds) ||
               !int.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out int ratio) ||
               seconds>86400 || ratio>1000)return false;
            remaining=seconds;
            progress=ratio;
            completed=false;
            return true;
        }
        void OpenDetails() {
            if(!ready)return;
            Restore();
            Send("details");
        }
        string Digits() {
            var time=TimeSpan.FromSeconds(Math.Max(0,remaining));
            return time.ToString(remaining>=3600?@"h\:mm\:ss":@"m\:ss",CultureInfo.InvariantCulture);
        }
        void DisplayClock() {
            var digits=Digits();
            var suffix=completed?" · Завершено":active?"":" · Пауза";
            var name=ready && track.Length>0?"Sona · "+track:"Sona";
            var label=ready?name+suffix:name;
            if(Text!=label)Text=label;
            // .NET Framework NotifyIcon allows at most 63 UTF-16 code units.
            if(remaining>=0)suffix+=" · "+digits;
            if(name.Length+suffix.Length>63)name=name.Substring(0,62-suffix.Length)+"…";
            var hint=ready?name+suffix:"Sona";
            if(tray.Text!=hint)tray.Text=hint;
            var caption=completed?"Завершённый сеанс":remaining>=0?"Осталось · "+digits:"Таймер";
            if(details.Text!=caption)details.Text=caption;
            details.Enabled=ready;
            play.Text=active?"Пауза":completed?"Повторить":"Слушать";
            UpdateTaskbar();
        }

        // The shell owns the presentation, including high contrast and theme.
        // No dependency on a specific Explorer build or on a running taskbar.
        [ComImport,Guid("56FDF344-FD6D-11D0-958A-006097C9A090")]
        class TaskbarList { }
        [ComImport,Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList3 {
            void HrInit();
            void AddTab(IntPtr window);
            void DeleteTab(IntPtr window);
            void ActivateTab(IntPtr window);
            void SetActiveAlt(IntPtr window);
            void MarkFullscreenWindow(IntPtr window,[MarshalAs(UnmanagedType.Bool)]bool fullScreen);
            void SetProgressValue(IntPtr window,ulong completed,ulong total);
            void SetProgressState(IntPtr window,uint flags);
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);
        static readonly int TaskbarCreated=RegisterWindowMessage("TaskbarButtonCreated");
        ITaskbarList3 taskbar;
        bool hasTaskbar;
        uint lastBar;
        int lastProgress=-1;
        protected override void WndProc(ref Message message) {
            if(FrameEvent(ref message))return;
            base.WndProc(ref message);
            if(message.Msg==TaskbarCreated && TaskbarCreated!=0 && !disposingNow) {
                hasTaskbar=true;
                lastBar=0;
                lastProgress=-1;
                UpdateTaskbar();
            }
        }
        void ReleaseTaskbar() {
            hasTaskbar=false;
            if(taskbar!=null)Marshal.ReleaseComObject(taskbar);
            taskbar=null;
        }
        void UpdateTaskbar() {
            if(!hasTaskbar || !IsHandleCreated || disposingNow)return;
            const uint None=0,Normal=2,Paused=8;
            uint state=!ready||remaining<0?None:active?Normal:Paused;
            if(state==lastBar && (state==None || lastProgress==progress))return;
            try {
                if(taskbar==null) {
                    taskbar=(ITaskbarList3)new TaskbarList();
                    taskbar.HrInit();
                }
                if(state!=None)taskbar.SetProgressValue(Handle,(ulong)progress,1000);
                taskbar.SetProgressState(Handle,state);
                lastBar=state;
                lastProgress=progress;
            } catch(COMException) { ReleaseTaskbar(); }
              catch(InvalidCastException) { ReleaseTaskbar(); }
        }
    }
}
