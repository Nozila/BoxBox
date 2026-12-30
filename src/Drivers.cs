using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// One driver of a real part of this computer, and what Windows Update offers for it. Only read: installing stays with Windows.
    public sealed class Drive_
    {
        public string Kind, Name, Version, Offer; public DateTime? Date, OfferDate; internal bool Looked; internal int Rank; internal string Device;
        /// 1: there is a newer one. -1: what Windows offers is older than the one installed. 0: nothing to do.
        public int Newer { get { if (Offer == null) return 0; Version a, b; if (System.Version.TryParse(Version, out a) && System.Version.TryParse(Offer, out b) && a.Major == b.Major) return Math.Sign(b.CompareTo(a)); return Date == null || OfferDate == null ? 0 : Math.Sign(OfferDate.Value.CompareTo(Date.Value)); } }
    }
    public static class Drivers
    {
        /// What people know each group by, from the most important to the least. The order is the order on the screen.
        static readonly string[] Groups = { "Display|Vídeo", "Net|Rede", "Bluetooth|Bluetooth", "MEDIA|Som", "SCSIAdapter|Armazenamento", "HDC|Armazenamento", "System|Processador e placa-mãe" };
        internal static List<Drive_> Read()
        {
            List<Drive_> l = new List<Drive_>(); try
            {
                using (Microsoft.Win32.RegistryKey b = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64)) using (Microsoft.Win32.RegistryKey all = b.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class"))
                {
                    if (all == null) return l; foreach (string id in all.GetSubKeyNames()) try
                    {
                        using (Microsoft.Win32.RegistryKey k = all.OpenSubKey(id)) { string c = k == null ? null : k.GetValue("Class") as string; if (c == null || !Array.Exists(Groups, delegate(string g) { return g.StartsWith(c + "|"); })) continue; foreach (string n in k.GetSubKeyNames()) if (Regex.IsMatch(n, @"^\d{4}$")) try { using (Microsoft.Win32.RegistryKey d = k.OpenSubKey(n)) { if (d == null) continue; Drive_ one = From(c, d.GetValue("DriverDesc") as string, d.GetValue("DriverVersion") as string, d.GetValue("DriverDate") as string, d.GetValue("ProviderName") as string, d.GetValue("MatchingDeviceId") as string); if (one != null && !l.Exists(delegate(Drive_ x) { return x.Name == one.Name && x.Version == one.Version; })) l.Add(one); } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } }
                    }
                    catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { }
                }
            }
            catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } catch (System.IO.IOException) { } l.Sort(delegate(Drive_ x, Drive_ y) { return x.Rank != y.Rank ? x.Rank.CompareTo(y.Rank) : string.CompareOrdinal(x.Name, y.Name); }); return l;
        }
        /// null: not a part of the computer that has a driver worth looking at. The ones made by Windows itself come with its own updates; the virtual ones belong to a program.
        internal static Drive_ From(string group, string name, string version, string date, string maker, string device)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(version) || Regex.IsMatch(maker ?? "", "^Microsoft", RegexOptions.IgnoreCase) || !Regex.IsMatch(device ?? "", group == "Bluetooth" ? @"^(?:usb|pci)\\" : @"^(?:pci|hdaudio|intelaudio)\\", RegexOptions.IgnoreCase)) return null;
            if (group == "System" && !Regex.IsMatch(name, "Management Engine Interface|Chipset|Dynamic Tuning|PSP Device", RegexOptions.IgnoreCase) || group == "MEDIA" && !Regex.IsMatch(name, "High Definition Audio|Realtek|Conexant|Cirrus|IDT", RegexOptions.IgnoreCase)) return null;
            Drive_ d = new Drive_(); d.Rank = Array.FindIndex(Groups, delegate(string g) { return g.StartsWith(group + "|"); }); if (d.Rank < 0) return null; d.Kind = Groups[d.Rank].Split('|')[1]; d.Name = Clean(name); d.Version = version; d.Device = device; DateTime t; if (DateTime.TryParseExact(date ?? "", new string[] { "M-d-yyyy", "MM-dd-yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && t.Year >= 2010) d.Date = t; /* Intel dates some of them 1968 on purpose, so that any other wins */ return d;
        }
        internal static string Clean(string s) { return Regex.Replace(Regex.Replace(s, @"\((?:R|TM|C)\)|®|™", "", RegexOptions.IgnoreCase), @"\s*#\d+$|\s{2,}", " ").Trim(); }
        /// The number as the maker writes it: the one of NVIDIA is hidden in the last digits.
        internal static string Said(Drive_ d) { return d.Name.StartsWith("NVIDIA") && d.Kind == "Vídeo" ? Changes.Short(d.Version) : d.Version; }

        /// Asks Windows Update which drivers it has for this computer. It only searches: nothing is downloaded and nothing is installed. null: it answered; otherwise why not.
        internal static string Search(List<Drive_> mine)
        {
            object session = null; try
            {
                Type t = Type.GetTypeFromProgID("Microsoft.Update.Session"); if (t == null) return Lang.T("O Windows Update não está disponível neste computador."); session = Activator.CreateInstance(t); object found = Call(Call(session, "CreateUpdateSearcher"), "Search", "IsInstalled=0 and Type='Driver'"), list = Get(found, "Updates"); int n = Convert.ToInt32(Get(list, "Count")); List<string[]> offers = new List<string[]>();
                for (int i = 0; i < n; i++) { object u = list.GetType().InvokeMember("Item", BindingFlags.GetProperty, null, list, new object[] { i }); offers.Add(new string[] { Get(u, "Title") as string, Get(u, "DriverModel") as string, Convert.ToDateTime(Get(u, "DriverVerDate")).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Get(u, "DriverClass") as string }); } Match_(mine, offers); Firmware = Firm(offers); Offers = Joined_(mine, offers, delegate { Official.Ask(mine); }); return null;
            }
            catch (TargetInvocationException) { return Lang.T("O Windows Update não respondeu. Confira a internet e tente de novo."); } catch (COMException) { return Lang.T("O Windows Update não respondeu. Confira a internet e tente de novo."); } catch (MissingMemberException) { return Lang.T("O Windows Update não respondeu. Confira a internet e tente de novo."); } catch (InvalidCastException) { return Lang.T("O Windows Update não respondeu. Confira a internet e tente de novo."); } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou consultar as atualizações."); }
            finally { if (session != null && Marshal.IsComObject(session)) Marshal.ReleaseComObject(session); }
        }
        internal static List<string[]> Offers = new List<string[]>(); // the last answer, to be kept
        /// The answer of Windows with what the maker of the computer added to it, written the same way, so both are there when the window opens again.
        internal static List<string[]> Joined_(List<Drive_> mine, List<string[]> offers, Action ask)
        {
            Dictionary<Drive_, string> was = new Dictionary<Drive_, string>(); foreach (Drive_ d in mine) was[d] = d.Offer; ask(); List<string[]> l = new List<string[]>(offers); foreach (Drive_ d in mine) if (d.Offer != null && d.Offer != was[d]) l.Add(new string[] { d.Offer, d.Name, d.OfferDate == null ? "" : d.OfferDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "" }); return l;
        }
        /// What Windows Update said the last time, put again beside the drivers of now. false: what was kept is of no use.
        internal static bool Back(List<Drive_> mine, string kept) { if (kept == null) return false; try { List<string[]> l = Ai.Js().Deserialize<List<string[]>>(kept); if (l == null || l.Exists(delegate(string[] o) { return o == null || o.Length < 3; })) return false; Match_(mine, l); Firmware = Firm(l); return true; } catch (ArgumentException) { } catch (InvalidOperationException) { } return false; }
        /// Firmware of the computer, the BIOS included, that the maker sends through Windows itself.
        internal static List<string> Firmware = new List<string>(); internal static List<string> Firm(List<string[]> offers) { List<string> l = new List<string>(); foreach (string[] o in offers) if (o.Length > 3 && "Firmware".Equals(o[3], StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(o[0])) l.Add(Clean(o[0])); return l; }
        /// offers: title, model and date, as Windows Update writes them. The version is only in the title.
        internal static void Match_(List<Drive_> mine, List<string[]> offers)
        {
            foreach (Drive_ d in mine) { d.Looked = true; d.Offer = null; d.OfferDate = null; } foreach (string[] o in offers) { Match v = Regex.Match(o[0] ?? "", @"(\d+(?:\.\d+){1,3})\)?\s*$"); if (!v.Success) continue; string model = Clean(o[1] ?? ""); DateTime when; bool dated = DateTime.TryParseExact(o[2] ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out when); foreach (Drive_ d in mine) { if (!d.Name.Equals(model, StringComparison.OrdinalIgnoreCase)) continue; System.Version a, b; if (d.Offer != null && System.Version.TryParse(d.Offer, out a) && System.Version.TryParse(v.Groups[1].Value, out b) && b <= a) continue; d.Offer = v.Groups[1].Value; d.OfferDate = dated ? when : (DateTime?)null; } }
        }
        static object Call(object o, string name, params object[] with) { return o.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, o, with); }
        static object Get(object o, string name) { return o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null); }
    }
}
