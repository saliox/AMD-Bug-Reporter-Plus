// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace AmdBugReporter
{
    // Un seul échantillon de contexte reste en mémoire. Aucun titre, contenu ou chemin n’est archivé.
    internal sealed class Contexte
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder name,ref int length);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        static readonly string[] JeuxConnus={"cs2.exe","Cyberpunk2077.exe","VALORANT-Win64-Shipping.exe","FortniteClient-Win64-Shipping.exe",
            "League of Legends.exe","r5apex.exe","RainbowSix.exe","GTA5.exe","GTA5_Enhanced.exe","RocketLeague.exe","Overwatch.exe","eldenring.exe","RustClient.exe","Warframe.x64.exe"};
        string nom="";
        DateTime premier, dernier;
        public void Oublier(){nom="";dernier=premier=default;}
        public static string Jeu(string chemin)
        {
            string f=chemin.Split('\\').Last();
            if(!Regex.IsMatch(f,@"^[a-zA-Z0-9._ +()\-]{1,60}\.exe$",RegexOptions.IgnoreCase)
               ||Regex.IsMatch(f,@"launch|setup|install|crash|helper|report|anti.?cheat|redist|overlay|unins|updat|service|bootstrap|shippingserver",RegexOptions.IgnoreCase))return "";
            if(JeuxConnus.Contains(f,StringComparer.OrdinalIgnoreCase))return f;
            if(Regex.IsMatch(chemin,@"\\(?:steamapps\\common|Epic Games|GOG Games|GOG Galaxy\\Games|XboxGames|Ubisoft Game Launcher\\games)\\[^\\]+\\",RegexOptions.IgnoreCase))return f;
            return "";
        }
        public void Observer()
        {
            var maintenant=DateTime.UtcNow;
            if((maintenant-dernier).TotalSeconds>25)nom="";
            var fenetre=GetForegroundWindow();
            if(fenetre==IntPtr.Zero || GetWindowThreadProcessId(fenetre,out int id)==0 || id==0)return;
            var proc=OpenProcess(0x1000,false,id); // PROCESS_QUERY_LIMITED_INFORMATION
            if(proc==IntPtr.Zero)return;
            try
            {
                int n=1024;var chemin=new StringBuilder(n);
                if(!QueryFullProcessImageName(proc,0,chemin,ref n))return;
                var exe=Jeu(chemin.ToString());
                if(exe!=""){
                    if(exe!=nom || maintenant-dernier>TimeSpan.FromSeconds(4))premier=maintenant;
                    nom=exe;dernier=maintenant;
                }
            }finally{CloseHandle(proc);}
        }
        public void Completer(Trace t)
        {
            if(nom!="" && t.Eligible && t.Application=="" && (t.Famille=="video"||t.Famille=="amd")
                && t.Quand>=premier && (t.Quand-dernier).TotalSeconds<=18)t.Jeu=nom;
        }
    }
}
