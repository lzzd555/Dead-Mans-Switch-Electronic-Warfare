// dotnet run --project Tools/VerifyAlarm [-p:GameDir=...]
// Run the production clock without launching RimWorld or changing a save.
using System;
using DMS.ElectronicWarfare;
using Verse;

var a = new IntVec3(20, 0, 20);
var b = new IntVec3(90, 0, 90);
int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    checks++;
}

foreach (bool high in new[] { false, true })
{
    var s = new EWAlarmState { High = high };
    int unit = high ? 3600 : 1800;
    s.Breach(a, 0);
    for (int t = 1; t <= 7 * unit; t++)
    {
        if (t % 90 == 0 && s.level > 1) s.Anomaly("Noise", b, t);
        s.Tick(t);
        int expected = t < 4 * unit ? 3 : t < 6 * unit ? 2 : t < 7 * unit ? 1 : 0;
        Check(s.level == expected, "deadline or minor event changed level");
        Check(expected == 0 ? !s.focus.IsValid : s.focus == a, "wrong incident");
    }
    s = new EWAlarmState { High = high };
    s.Breach(b, 0);
    int scanEnd = 8 * unit;
    for (int t = 0; t <= scanEnd; t++)
    {
        if (t % 30 == 0) s.Scan(a, t);
        s.Tick(t);
        Check(s.level == (t < 4 * unit ? 3 : t < 6 * unit ? 2 : 1), "scanner floor");
    }
    Check(s.focus == a && s.Remaining(scanEnd) == unit, "search active scanner");
    for (int t = scanEnd + 1; t <= scanEnd + 30 + unit; t++) s.Tick(t);
    Check(s.level == 0, "depowered scanner prevented recovery");
}

var alarm = new EWAlarmState();
for (int t = 0; t < 120; t++) alarm.Anomaly("Noise", a, t);
Check(alarm.level == 1, "one burst counted as multiple events");
alarm.Anomaly("Wreck", a, 180);
alarm.Anomaly("Sabotage", b, 600);
Check(alarm.level == 2 && alarm.reason == "Multiple", "three separate disturbances");
alarm.Contact(a, 800);
alarm.Tick(818);
Check(alarm.Fighting(818) && alarm.Remaining(818) == alarm.Duration, "active contact");
alarm.Contact(b, 850);
Check(alarm.level == 3 && alarm.reason == "Battle", "simultaneous contacts");
alarm = new EWAlarmState();
alarm.Contact(a, 100, camera: true);
Check(alarm.level == 2 && !alarm.Fighting(100), "camera supplied a live target");
for (int i = 0; i <= 720; i += 120) alarm.ReturnFire(100 + i);
Check(alarm.level == 3 && alarm.focus == a, "sustained return fire");
alarm = new EWAlarmState();
alarm.Loss(a, 0);
alarm.Loss(a, 1210);
alarm.Loss(a, 1350);
Check(alarm.level == 0, "stale loss");
alarm.Loss(b, 1600);
Check(alarm.level == 3 && alarm.reason == "Losses", "loss cluster");
Console.WriteLine($"Passed {checks} alert checks");
