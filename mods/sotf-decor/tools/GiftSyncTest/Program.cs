using SotfDecor;

// Two players share one gift box over a channel that loses, doubles and delays packets.
// Items must never be created. They may only be lost when a request was given up, which is counted.
int failures = 0;
void Check(bool ok, string what) { if (!ok) { failures++; Console.WriteLine("FAIL " + what); } }

(int created, int lost, int gaveUp, int done) Run(double loss, double twice, int maxDelay, int seed)
{
    var rnd = new Random(seed);
    var host = new GiftHostLedger();
    int box = 0, done = 0, gaveUp = 0;
    var players = new[] { new GiftClientRequest(), new GiftClientRequest() };
    var bags = new[] { 5, 5 };
    var wire = new List<(int due, bool toHost, int who, int id, GiftKind kind, GiftReply reply)>();

    void Put(int now, bool toHost, int who, int id, GiftKind kind, GiftReply reply)
    {
        for (int copies = rnd.NextDouble() < twice ? 2 : 1; copies > 0; copies--)
            if (rnd.NextDouble() >= loss) wire.Add((now + rnd.Next(1, maxDelay + 1), toHost, who, id, kind, reply));
    }

    for (int tick = 0; tick < 60000; tick++) // 0.1 s per tick
    {
        float now = tick * 0.1f;
        for (int p = 0; p < 2; p++)
        {
            var c = players[p];
            if (!c.Pending && tick < 58000 && rnd.Next(20) == 0)
            {
                bool put = bags[p] > 0 && rnd.Next(2) == 0;
                if (put) bags[p]--;
                c.Begin(put ? GiftKind.Put : GiftKind.Take, put ? 1 : 0, 1000 + tick / 10);
            }
            if (c.ShouldSend(now)) Put(tick, true, p, c.Id, c.Kind, default);
            else if (c.GaveUp(now))
            {
                gaveUp++;
                if (c.Kind == GiftKind.Put) bags[p]++;
                c.Cancel();
            }
        }
        foreach (var m in wire.Where(m => m.due <= tick).ToList())
        {
            wire.Remove(m);
            if (m.toHost)
            {
                var r = host.Handle((uint)m.who, m.id, m.kind, () =>
                {
                    if (m.kind == GiftKind.Put) { if (box > 0) return (false, 1); box = 1; return (true, 1); }
                    if (box == 0) return (false, 0);
                    box = 0; return (true, 1);
                });
                if (r is { } reply) Put(tick, false, m.who, m.id, m.kind, reply);
            }
            else if (players[m.who].TryComplete(m.reply))
            {
                done++;
                if (m.reply.Kind == GiftKind.Take && m.reply.Ok) bags[m.who]++;
                if (m.reply.Kind == GiftKind.Put && !m.reply.Ok) bags[m.who]++;
            }
        }
    }
    int total = bags[0] + bags[1] + box;
    return (Math.Max(0, total - 10), Math.Max(0, 10 - total), gaveUp, done);
}

foreach (var (name, loss, twice, delay) in new[]
         { ("clean", 0.0, 0.0, 1), ("doubled+late", 0.0, 0.3, 30), ("10% lost", 0.1, 0.1, 5), ("30% lost", 0.3, 0.1, 5) })
{
    int created = 0, lost = 0, gaveUp = 0, done = 0;
    for (int seed = 0; seed < 20; seed++)
    {
        var r = Run(loss, twice, delay, seed);
        created += r.created; lost += r.lost; gaveUp += r.gaveUp; done += r.done;
    }
    Console.WriteLine($"{name}: {done} requests answered, {gaveUp} given up, items created {created}, lost {lost}");
    Check(done > 1000, name + ": requests go through");
    if (gaveUp == 0) Check(created == 0 && lost == 0, name + ": items are kept");
    else Check(created + lost <= gaveUp, name + ": items differ only where a request was given up");
}

var cut = new GiftClientRequest();
cut.Begin(GiftKind.Put, 1, 1000);
int sends = 0; float t = 0;
for (; !cut.GaveUp(t) && t < 60; t += 0.1f) if (cut.ShouldSend(t)) sends++;
Check(sends == GiftClientRequest.MaxTries && t < 12, "a silent host is given up after about 10 s");
Console.WriteLine($"silent host: {sends} tries, gave up after {t:0.0} s");

Console.WriteLine(failures == 0 ? "PASS" : $"{failures} FAILED");
return failures == 0 ? 0 : 1;
