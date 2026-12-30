// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace AmdBugReporter
{
    internal static class OutilAmd
    {
        public static string Chemin()
        {
            foreach(var root in new[]{Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86})
            foreach(var rel in new[]{@"AMD\CNext\CNext\AMDBugReportTool.exe", @"AMD\RyzenMaster\bin\AMDBugReportTool.exe", @"AMD\CNext\CNext\AMDBugReportForm.exe"})
            {
                string p=Path.Combine(Environment.GetFolderPath(root),rel);
                if(File.Exists(p) && Signe(p)) return p;
            }
            return null;
        }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Fichier {public int Taille; [MarshalAs(UnmanagedType.LPWStr)] public string Nom; public IntPtr Handle, Sujet;}
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Confiance
        {
            public int Taille;
            public IntPtr Client, Serveur;
            public uint UI, Revocation, Choix;
            public IntPtr Objet;
            public uint Etat;
            public IntPtr Memoire, Url;
            public uint Options, Contexte;
            public IntPtr Signature;
        }
        [DllImport("wintrust.dll", ExactSpelling=true)]
        static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref Confiance infos);
        public static bool Signe(string chemin)
        {
            if(string.IsNullOrWhiteSpace(chemin)) return false;
            try
            {
                var f=new Fichier{Taille=Marshal.SizeOf(typeof(Fichier)),Nom=chemin};
                var pt=Marshal.AllocHGlobal(f.Taille);
                try
                {
                    Marshal.StructureToPtr(f,pt,false);
                    var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                    var test=new Confiance{Taille=Marshal.SizeOf(typeof(Confiance)),UI=2,Choix=1,Objet=pt,Options=0x1000};
                    if(WinVerifyTrust(new IntPtr(-1),ref action,ref test)!=0) return false;
                } finally {Marshal.DestroyStructure(pt,typeof(Fichier)); Marshal.FreeHGlobal(pt);}
                using(var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(chemin)))
                {
                    var n=cert.GetNameInfo(X509NameType.SimpleName,false);
                    return new[]{"Advanced Micro Devices","Advanced Micro Devices, Inc.","Advanced Micro Devices, Inc"}.Contains(n,StringComparer.OrdinalIgnoreCase);
                }
            } catch {return false;}
        }
        public static IEnumerable<Process> Instances()
        {
            var sid=Process.GetCurrentProcess().SessionId;
            foreach(string nom in new[]{"AMDBugReportForm","AMDBugReportTool"})
            foreach(var p in Process.GetProcessesByName(nom))
            {
                bool valide=false;
                try {valide=p.SessionId==sid && p.MainWindowHandle!=IntPtr.Zero && Signe(p.MainModule.FileName);} catch {}
                if(valide) yield return p;
                else p.Dispose();
            }
        }
        // The signed launcher can outlive the form and have its own window.
        // Ignore it only when a single, separately signed form is identifiable.
        static Process Fenetre(bool initial)
        {
            var tous=Instances().ToArray();
            Process retenu=null;
            try{
                var forms=tous.Where(p=>p.ProcessName=="AMDBugReportForm").ToArray();
                if(forms.Length>1)throw new FormulaireOccupe();
                if(forms.Length==1)retenu=forms[0];
                else if(initial && tous.Length==1 && tous[0].MainWindowTitle=="AMD Bug Report Tool")retenu=tous[0];
                else if(initial && tous.Length>0)throw new FormulaireOccupe();
                return retenu;
            }finally{foreach(var p in tous)if(p!=retenu)p.Dispose();}
        }
        public static Process Ouvrir(int delai=24000)
        {
            var avant=Fenetre(true);
            if(avant!=null)return avant;
            var fichier=Chemin() ?? throw new InvalidOperationException("Outil AMD signé introuvable.");
            var launch=new ProcessStartInfo(fichier){WorkingDirectory=Path.GetDirectoryName(fichier),UseShellExecute=false};
            using(var exe=Process.Start(launch))
            {
                var sw=Stopwatch.StartNew();
                while(sw.ElapsedMilliseconds<delai)
                {
                    Thread.Sleep(500);
                    var formulaire=Fenetre(false);
                    if(formulaire!=null)return formulaire;
                }
            }
            throw new InvalidOperationException("Formulaire AMD signé non détecté dans le délai prévu.");
        }
    }
}
