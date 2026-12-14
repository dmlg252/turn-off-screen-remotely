// Chrome Remote Desktop writes to the Application log: event 1 = client connected, 2 = disconnected.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Runtime.InteropServices;

sealed class RemoteSessions : IDisposable
{
    const string Source = "Provider[@Name='chromoting'] and (EventID=1 or EventID=2)";

    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

    readonly EventLogWatcher watcher = new EventLogWatcher(Query("*[System[" + Source + "]]"));

    public RemoteSessions(Action changed)
    {
        watcher.EventRecordWritten += delegate { changed(); };
        watcher.Enabled = true;
    }

    static EventLogQuery Query(string xpath) { return new EventLogQuery("Application", PathType.LogName, xpath); }

    // Replays the events since boot, so a missed or reordered notification cannot leave a wrong state.
    public static bool AnyConnected()
    {
        var clients = new HashSet<string>();
        using (var reader = new EventLogReader(Query("*[System[" + Source + " and TimeCreated[timediff(@SystemTime) <= " + GetTickCount64() + "]]]")))
        {
            for (EventRecord e = reader.ReadEvent(); e != null; e = reader.ReadEvent())
            {
                using (e)
                {
                    string client = e.Properties.Count > 0 ? Convert.ToString(e.Properties[0].Value) : "";
                    if (e.Id == 1) clients.Add(client); else clients.Remove(client);
                }
            }
        }
        return clients.Count > 0;
    }

    public void Dispose() { watcher.Dispose(); }
}
