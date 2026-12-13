using BLIS.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BLIS.Web.Services;

/// <summary>GPS position reported by the phone/browser.</summary>
public record GeoPosition(double Latitude, double Longitude, double Accuracy);

public record CheckInResult(bool Ok, string Message, CheckInZone? Zone = null, double Distance = 0);

/// <summary>Teacher check-in / check-out inside a school zone (geofence). Check-out adds the hours to salary.</summary>
public class CheckInService(IDbContextFactory<AppDbContext> factory)
{
    /// <summary>Great-circle distance in metres (haversine).</summary>
    public static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000;
        double ToRad(double d) => d * Math.PI / 180;
        var dLat = ToRad(lat2 - lat1);
        var dLon = ToRad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    /// <summary>Nearest active zone and the distance to its centre, or null when no zone is set up.</summary>
    public static (CheckInZone zone, double distance)? Nearest(IEnumerable<CheckInZone> zones, GeoPosition pos)
        => zones.Where(z => z.IsActive)
            .Select(z => (zone: z, distance: DistanceMeters(z.Latitude, z.Longitude, pos.Latitude, pos.Longitude)))
            .OrderBy(x => x.distance - x.zone.RadiusMeters)
            .Select(x => ((CheckInZone, double)?)x)
            .FirstOrDefault();

    public async Task<TeacherCheckIn?> OpenSessionAsync(int teacherId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var today = DateTime.Today;
        return await db.TeacherCheckIns.Include(c => c.Zone)
            .Where(c => c.TeacherId == teacherId && c.CheckOutAt == null && c.CheckInAt >= today)
            .OrderByDescending(c => c.CheckInAt).FirstOrDefaultAsync();
    }

    private async Task<CheckInResult> InZoneAsync(AppDbContext db, GeoPosition pos)
    {
        var zones = await db.CheckInZones.Where(z => z.IsActive).ToListAsync();
        var near = Nearest(zones, pos);
        if (near == null) return new(false, "NO_ZONE");
        var (zone, dist) = near.Value;
        return dist <= zone.RadiusMeters ? new(true, "", zone, dist) : new(false, "OUTSIDE_ZONE", zone, dist);
    }

    public async Task<CheckInResult> CheckInAsync(int teacherId, GeoPosition pos)
    {
        await using var db = await factory.CreateDbContextAsync();
        var zone = await InZoneAsync(db, pos);
        if (!zone.Ok) return zone;
        var today = DateTime.Today;
        if (await db.TeacherCheckIns.AnyAsync(c => c.TeacherId == teacherId && c.CheckOutAt == null && c.CheckInAt >= today))
            return new(false, "ALREADY_IN");
        db.TeacherCheckIns.Add(new TeacherCheckIn
        {
            TeacherId = teacherId, ZoneId = zone.Zone!.Id, CheckInAt = DateTime.Now,
            InLatitude = pos.Latitude, InLongitude = pos.Longitude, InAccuracy = Math.Round(pos.Accuracy), InDistance = Math.Round(zone.Distance)
        });
        await db.SaveChangesAsync();
        return zone;
    }

    public async Task<CheckInResult> CheckOutAsync(int teacherId, GeoPosition pos)
    {
        await using var db = await factory.CreateDbContextAsync();
        var zone = await InZoneAsync(db, pos);
        if (!zone.Ok) return zone;
        var today = DateTime.Today;
        var open = await db.TeacherCheckIns
            .Where(c => c.TeacherId == teacherId && c.CheckOutAt == null && c.CheckInAt >= today)
            .OrderByDescending(c => c.CheckInAt).FirstOrDefaultAsync();
        if (open == null) return new(false, "NOT_IN");
        open.CheckOutAt = DateTime.Now;
        open.OutLatitude = pos.Latitude; open.OutLongitude = pos.Longitude;
        open.OutAccuracy = Math.Round(pos.Accuracy); open.OutDistance = Math.Round(zone.Distance);
        await FinishAsync(db, open);
        return zone;
    }

    /// <summary>Admin sets (or corrects) the check-out time, e.g. when a teacher forgot to check out.</summary>
    public async Task SetCheckOutAsync(int id, DateTime checkOutAt, string note)
    {
        await using var db = await factory.CreateDbContextAsync();
        var c = await db.TeacherCheckIns.FindAsync(id) ?? throw new InvalidOperationException("Not found");
        if (checkOutAt <= c.CheckInAt) throw new InvalidOperationException("Check-out must be after check-in");
        c.CheckOutAt = checkOutAt;
        c.ManualCheckOut = true;
        c.Note = note ?? "";
        await FinishAsync(db, c);
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var c = await db.TeacherCheckIns.FindAsync(id);
        if (c == null) return;
        if (c.TeachingLogId is int logId && await db.TeachingLogs.FindAsync(logId) is { } log) db.TeachingLogs.Remove(log);
        db.TeacherCheckIns.Remove(c);
        await db.SaveChangesAsync();
    }

    /// <summary>Computes hours and creates/updates the matching teaching-hours row used by payroll.</summary>
    private static async Task FinishAsync(AppDbContext db, TeacherCheckIn c)
    {
        c.Hours = Math.Round((decimal)(c.CheckOutAt!.Value - c.CheckInAt).TotalHours, 2);
        var note = $"Check-in {c.CheckInAt:HH:mm}-{c.CheckOutAt:HH:mm}";
        TeachingLog? log = c.TeachingLogId is int id ? await db.TeachingLogs.FindAsync(id) : null;
        if (log == null)
        {
            log = new TeachingLog { TeacherId = c.TeacherId };
            db.TeachingLogs.Add(log);
        }
        log.Date = c.CheckInAt.Date;
        log.Hours = c.Hours;
        log.Note = note;
        await db.SaveChangesAsync();
        c.TeachingLogId = log.Id;
        await db.SaveChangesAsync();
    }
}
