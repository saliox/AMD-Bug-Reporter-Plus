// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
namespace AmdBugReporter
{
    // Échanges limités à des contrôles WinForms du processus AMD signé.
    internal partial class Champs
    {
        readonly int pid;
        readonly IntPtr fen;
        readonly Dictionary<string,IntPtr> ctrls=new();
        public Champs(Process p):this(p.Id,p.MainWindowHandle){}
#if TESTS
        internal Champs(IntPtr maquette):this(Process.GetCurrentProcess().Id,maquette){}
#endif
        Champs(int id,IntPtr handle)
        {
            pid=id;
            fen=handle;
            var root=AutomationElement.FromHandle(fen);
            if(root.Current.ProcessId!=pid || root.Current.Name!="AMD Bug Report Tool")
                throw new InvalidOperationException("Titre du formulaire AMD non reconnu.");
            foreach(AutomationElement e in root.FindAll(TreeScope.Descendants,Condition.TrueCondition))
            {
                var a=e.Current;
                if(a.ProcessId!=pid || a.NativeWindowHandle==0 || string.IsNullOrEmpty(a.AutomationId)) continue;
                if(a.AutomationId=="comboBoxAffectedApplication"){
                    ctrls.Add("selecteur",new IntPtr(a.NativeWindowHandle));
                    var app=e.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
                    if(app.Count==1) ctrls.Add("jeu",new IntPtr(app[0].Current.NativeWindowHandle));
                }
                if(a.AutomationId=="textBoxAffectedApps" && a.ControlType==ControlType.Edit)
                    ctrls.Add("textBoxAffectedApps",new IntPtr(a.NativeWindowHandle));
                if(new[]{"btnRestartSend","btnCloseNoSend","checkBoxAMDSoftware","m_chkAMDRyzenMaster","checkBoxChipset","checkBoxAMDSmartAccessMemory","checkboxDIME","checkBoxSmartShiftMax","textBoxDescription","textBoxSteps","m_txtURLText","textBoxEmail","customComboBoxSymptomsBox","DriverRegressionBox","checkBoxDataCopy","customComboBoxPowerSupplyWattage","m_lblBRTText"}.Contains(a.AutomationId))
                    ctrls.Add(a.AutomationId,new IntPtr(a.NativeWindowHandle));
            }
        }
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent, IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr res);
        IntPtr Ctrl(string nom)
        {
            if(!ctrls.TryGetValue(nom,out var h)) throw new InvalidOperationException("Champ AMD absent • "+nom);
            Verifier(h);
            return h;
        }
        void Verifier(IntPtr h)
        {
            if(GetWindowThreadProcessId(h,out var n)==0 || n!=pid || (h!=fen&&!IsChild(fen,h)))
                throw new InvalidOperationException("La fenêtre AMD a changé.");
        }
        int Msg(IntPtr h,uint msg,int w=0,IntPtr l=default)
        {
            Verifier(h);
            if(SendMessageTimeout(h,msg,new IntPtr(w),l,0x23,2500,out var res)==IntPtr.Zero)
                throw new InvalidOperationException("AMD ne répond pas ou fonctionne avec d’autres droits.");
            return unchecked((int)res.ToInt64());
        }
        string Lire(IntPtr h, int index=-1)
        {
            int taille=index<0?Msg(h,14):Msg(h,0x149,index);
            if(taille<0 || taille>16000) throw new InvalidOperationException("Champ AMD illisible.");
            var mem=Marshal.AllocHGlobal(2*(taille+2));
            try {
                int n=index<0?Msg(h,13,taille+1,mem):Msg(h,0x148,index,mem);
                if(n<0||n>taille) throw new InvalidOperationException("Liste AMD modifiée.");
                return Marshal.PtrToStringUni(mem,n);
            } finally {Marshal.FreeHGlobal(mem);}
        }
        public string Lire(string nom)=>Lire(Ctrl(nom));
        public string[] Choix(string nom)
        {
            var h=Ctrl(nom);
            int total=Msg(h,0x146);
            if(total<0||total>250) throw new InvalidOperationException("Liste AMD inconnue.");
            return Enumerable.Range(0,total).Select(i=>Lire(h,i)).ToArray();
        }
    }
}
