// ADLdapEventAnalyzer - Discovery.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Finds the forest, its domains and their domain controllers with System.DirectoryServices.ActiveDirectory
// (no RSAT, no PowerShell modules). Everything runs as the current user.
using System;
using System.Collections.Generic;
using System.DirectoryServices.ActiveDirectory;
using System.Linq;

namespace ADLdapEventAnalyzer
{
    public static class Discovery
    {
        public static string CurrentForest(Logger log)
        {
            try
            {
                using (var f = Forest.GetCurrentForest()) return f.Name;
            }
            catch (Exception ex)
            {
                if (log != null) log.Warn("Could not read the current forest (is this computer domain-joined?): " + ex.Message);
                return "";
            }
        }

        public static List<string> ForestDomains(Logger log)
        {
            var list = new List<string>();
            try
            {
                using (var f = Forest.GetCurrentForest())
                {
                    foreach (Domain d in f.Domains) { list.Add(d.Name); d.Dispose(); }
                }
            }
            catch (Exception ex)
            {
                if (log != null) log.Warn("Forest domain discovery failed: " + ex.Message);
                try
                {
                    using (var d = Domain.GetCurrentDomain()) list.Add(d.Name);
                }
                catch (Exception ex2)
                {
                    if (log != null) log.Warn("Current domain could not be read either: " + ex2.Message);
                }
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        /// <summary>Domain controllers of a domain. If the name is a single DC rather than a domain, returns that DC.</summary>
        public static List<DcTarget> DomainControllers(string name, Logger log)
        {
            var list = new List<DcTarget>();
            name = (name ?? "").Trim().TrimEnd('.');
            if (name == "") return list;
            try
            {
                var ctx = new DirectoryContext(DirectoryContextType.Domain, name);
                using (var dom = Domain.GetDomain(ctx))
                {
                    foreach (DomainController dc in dom.FindAllDomainControllers())
                    {
                        list.Add(FromDc(dc, dom.Name));
                        dc.Dispose();
                    }
                }
                if (log != null) log.Verbose("Domain " + name + ": " + list.Count + " domain controller(s) found");
            }
            catch (Exception ex)
            {
                if (log != null) log.Debug("'" + name + "' is not reachable as a domain (" + ex.Message + "); trying it as a domain controller name");
                try
                {
                    var ctx = new DirectoryContext(DirectoryContextType.DirectoryServer, name);
                    using (var dc = DomainController.GetDomainController(ctx))
                    {
                        string dn = "";
                        try { dn = dc.Domain.Name; } catch { }
                        var t = FromDc(dc, dn);
                        t.Manual = true;
                        list.Add(t);
                    }
                    if (log != null) log.Verbose("'" + name + "' is a domain controller of " + list[0].Domain);
                }
                catch (Exception ex2)
                {
                    if (log != null) log.Warn("Could not find '" + name + "' as a domain or a domain controller: " + ex2.Message);
                }
            }
            return list.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static DcTarget FromDc(DomainController dc, string domain)
        {
            var t = new DcTarget { Name = dc.Name, Domain = domain };
            try { t.Site = dc.SiteName ?? ""; } catch { t.Site = ""; }
            try { t.OS = dc.OSVersion ?? ""; } catch { t.OS = ""; }
            try { t.Address = dc.IPAddress ?? ""; } catch { t.Address = ""; }
            return t;
        }
    }
}
