using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using Steamworks;

// Updates the EXISTING Quest Assistant Workshop item only, through the logged-in Steam client.
// Never calls CreateItem, SetItemTitle, SetItemVisibility, SetItemTags, SetItemPreview or any gallery API,
// so title, visibility, tags, cover and gallery stay exactly as they are on Steam. No credentials are used.
//   WorkshopUpdate check                  query and print the item (owner, visibility, size, gallery)
//   WorkshopUpdate submit <content dir>   upload content + description, change note from its mod.config
static class Program
{
    const uint App = 1038080;
    static readonly PublishedFileId_t Item = new PublishedFileId_t(3860583670);

    static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "check";
        if (mode != "check" && !(mode == "submit" && args.Length == 2)) { Console.WriteLine("usage: check | submit <content dir>"); return 1; }
        if (!SteamAPI.Init()) { Console.WriteLine("SteamAPI.Init failed (is Steam running and logged in?)"); return 2; }
        try
        {
            Console.WriteLine($"user={SteamUser.GetSteamID().m_SteamID} app={SteamUtils.GetAppID().m_AppId}");
            if (SteamUtils.GetAppID().m_AppId != App) { Console.WriteLine("wrong app id"); return 3; }
            var before = Query("before", out uint galleryBefore);
            if (before == null) return 4;
            if (before.Value.m_ulSteamIDOwner != SteamUser.GetSteamID().m_SteamID) { Console.WriteLine("not the owner; abort"); return 5; }
            if (mode != "submit") return 0;

            string folder = Path.GetFullPath(args[1]);
            var cfg = new XmlDocument();
            cfg.Load(Path.Combine(folder, "mod.config"));
            string description = cfg.SelectSingleNode("/ModConfiguration/Description").InnerText;
            string note = cfg.SelectSingleNode("/ModConfiguration/ChangeNode").InnerText;
            long size = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            Console.WriteLine($"content={folder} bytes={size} description={description.Length} chars");
            foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) Console.WriteLine($"  {Path.GetRelativePath(folder, f)} {new FileInfo(f).Length}");
            if (description.Length > 8000) { Console.WriteLine("description exceeds 8000 characters"); return 6; }

            var handle = SteamUGC.StartItemUpdate(new AppId_t(App), Item);
            if (handle == UGCUpdateHandle_t.Invalid) { Console.WriteLine("StartItemUpdate invalid"); return 6; }
            if (!SteamUGC.SetItemContent(handle, folder)) { Console.WriteLine("SetItemContent failed"); return 7; }
            if (!SteamUGC.SetItemDescription(handle, description)) { Console.WriteLine("SetItemDescription failed"); return 8; }
            SubmitItemUpdateResult_t? result = null;
            bool io = false;
            var cr = CallResult<SubmitItemUpdateResult_t>.Create((r, failure) => { result = r; io = failure; });
            cr.Set(SteamUGC.SubmitItemUpdate(handle, note));
            var deadline = DateTime.UtcNow.AddMinutes(10);
            while (result == null && DateTime.UtcNow < deadline)
            {
                SteamAPI.RunCallbacks();
                var status = SteamUGC.GetItemUpdateProgress(handle, out ulong done, out ulong total);
                Console.Write($"\r{status} {done}/{total}      ");
                Thread.Sleep(250);
            }
            Console.WriteLine();
            // On a timeout or failure, re-run "check" before anything else; never create a new item.
            if (result == null) { Console.WriteLine("timeout waiting for SubmitItemUpdate"); return 9; }
            Console.WriteLine($"Submitted {result.Value.m_eResult} id={result.Value.m_nPublishedFileId.m_PublishedFileId} " +
                $"needsAgreement={result.Value.m_bUserNeedsToAcceptWorkshopLegalAgreement} ioFailure={io}");
            if (result.Value.m_eResult != EResult.k_EResultOK || io) return 10;

            Thread.Sleep(3000);
            var after = Query("after", out uint galleryAfter);
            if (after == null) return 11;
            bool ok = after.Value.m_eVisibility == before.Value.m_eVisibility && galleryAfter == galleryBefore &&
                after.Value.m_nFileSize == size && after.Value.m_rgchTitle == before.Value.m_rgchTitle &&
                after.Value.m_rgchDescription == description;
            Console.WriteLine($"verify visibility={after.Value.m_eVisibility == before.Value.m_eVisibility} gallery={galleryBefore}->{galleryAfter} " +
                $"fileSize={after.Value.m_nFileSize}/{size} title={after.Value.m_rgchTitle == before.Value.m_rgchTitle} description={after.Value.m_rgchDescription == description}");
            return ok ? 0 : 12;
        }
        finally { SteamAPI.Shutdown(); }
    }

    static SteamUGCDetails_t? Query(string label, out uint gallery)
    {
        gallery = 0;
        var q = SteamUGC.CreateQueryUGCDetailsRequest(new[] { Item }, 1);
        SteamUGC.SetReturnLongDescription(q, true);
        SteamUGC.SetReturnAdditionalPreviews(q, true);
        SteamUGC.SetAllowCachedResponse(q, 0);
        SteamUGCQueryCompleted_t? done = null;
        var cr = CallResult<SteamUGCQueryCompleted_t>.Create((r, failure) => done = r);
        cr.Set(SteamUGC.SendQueryUGCRequest(q));
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (done == null && DateTime.UtcNow < deadline) { SteamAPI.RunCallbacks(); Thread.Sleep(100); }
        try
        {
            if (done == null || done.Value.m_eResult != EResult.k_EResultOK || done.Value.m_unNumResultsReturned < 1)
            { Console.WriteLine($"[{label}] query failed {done?.m_eResult}"); return null; }
            SteamUGC.GetQueryUGCResult(q, 0, out var d);
            SteamUGC.GetQueryUGCPreviewURL(q, 0, out string preview, 1024);
            gallery = SteamUGC.GetQueryUGCNumAdditionalPreviews(q, 0);
            Console.WriteLine($"[{label}] result={d.m_eResult} title='{d.m_rgchTitle}' owner={d.m_ulSteamIDOwner} visibility={d.m_eVisibility} " +
                $"tags='{d.m_rgchTags}' updated={DateTimeOffset.FromUnixTimeSeconds(d.m_rtimeUpdated):u} fileSize={d.m_nFileSize} " +
                $"previewSize={d.m_nPreviewFileSize} galleryImages={gallery} banned={d.m_bBanned}");
            Console.WriteLine($"[{label}] preview={preview}");
            string desc = d.m_rgchDescription ?? "";
            Console.WriteLine($"[{label}] description ({desc.Length} chars) starts: {desc.Substring(0, Math.Min(120, desc.Length)).Replace("\n", " / ")}");
            return d;
        }
        finally { SteamUGC.ReleaseQueryUGCRequest(q); }
    }
}
