using System.Text.RegularExpressions;
using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Domain.Entities;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

public sealed class ScheduleCategoryService
{
    private readonly DaylineDbContext _db;
    public ScheduleCategoryService(DaylineDbContext db) => _db = db;

    private static readonly Regex ColorRegex = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    public async Task<IResult> ListAsync(ActorContext actor, CancellationToken ct)
    {
        var items = await _db.ScheduleCategories.AsNoTracking()
            .Where(c => c.OwnerId == actor.UserId)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .Select(c => new ScheduleCategoryDto(c.Id, c.Name, c.Color, c.SortOrder, c.Version))
            .ToListAsync(ct);
        return Results.Json(new { items, nextCursor = (string?)null });
    }

    public async Task<IResult> CreateAsync(ActorContext actor, ScheduleCategoryRequest req, CancellationToken ct)
    {
        var name = (req.Name ?? string.Empty).Trim();
        if (name.Length is < 1 or > 50) return ApiErrors.Validation("名称去除首尾空白后须为 1–50 字符。", "name");
        var color = req.Color ?? "#2563EB";
        if (!ColorRegex.IsMatch(color)) return ApiErrors.Validation("颜色须为 #RRGGBB。", "color");

        var dup = await _db.ScheduleCategories.AnyAsync(c => c.OwnerId == actor.UserId && c.Name == name, ct);
        if (dup) return ApiErrors.Conflict("同名分类已存在。", "DUPLICATE_CATEGORY");

        var c = new ScheduleCategory
        {
            Id = Guid.NewGuid(), OwnerId = actor.UserId, Name = name, Color = color,
            SortOrder = req.SortOrder ?? 0, Version = 1
        };
        _db.ScheduleCategories.Add(c);
        await _db.SaveChangesAsync(ct);
        return Results.Json(new ScheduleCategoryDto(c.Id, c.Name, c.Color, c.SortOrder, c.Version), statusCode: 201);
    }

    public async Task<IResult> PatchAsync(ActorContext actor, Guid id, ScheduleCategoryRequest req, CancellationToken ct)
    {
        var c = await _db.ScheduleCategories.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == actor.UserId, ct);
        if (c is null) return ApiErrors.NotFound();
        if (req.Name is not null)
        {
            var name = req.Name.Trim();
            if (name.Length is < 1 or > 50) return ApiErrors.Validation("名称去除首尾空白后须为 1–50 字符。", "name");
            var dup = await _db.ScheduleCategories.AnyAsync(x => x.OwnerId == actor.UserId && x.Name == name && x.Id != id, ct);
            if (dup) return ApiErrors.Conflict("同名分类已存在。", "DUPLICATE_CATEGORY");
            c.Name = name;
        }
        if (req.Color is not null)
        {
            if (!ColorRegex.IsMatch(req.Color)) return ApiErrors.Validation("颜色须为 #RRGGBB。", "color");
            c.Color = req.Color;
        }
        if (req.SortOrder is not null) c.SortOrder = req.SortOrder.Value;
        c.Version++;
        await _db.SaveChangesAsync(ct);
        return Results.Json(new ScheduleCategoryDto(c.Id, c.Name, c.Color, c.SortOrder, c.Version));
    }

    /// <summary>删除分类：解除关联，保留原日程与提醒（AT-UC43）。</summary>
    public async Task<IResult> DeleteAsync(ActorContext actor, Guid id, CancellationToken ct)
    {
        var c = await _db.ScheduleCategories.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == actor.UserId, ct);
        if (c is null) return ApiErrors.NotFound();
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var schedules = await _db.PersonalSchedules.Where(s => s.CategoryId == id && s.OwnerId == actor.UserId).ToListAsync(ct);
        foreach (var s in schedules) { s.CategoryId = null; s.Version++; }
        _db.ScheduleCategories.Remove(c);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }
}
