var checks = 0;
HudSharingChecks.Run((ok, message) => { if (!ok) throw new Exception(message); checks++; });
Console.WriteLine($"Passed {checks} HUD sharing checks.");
