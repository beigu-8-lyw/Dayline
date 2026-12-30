using Dayline.Api.Common;
using Dayline.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

public sealed partial class TaskService
{
    public async Task<IResult> Checklist(Guid owner, Guid id, ChecklistInput input, string? version)
    {
        var t = await Owned(owner).SingleOrDefaultAsync(x => x.Id == id);
        if (t == null) return ApiErrors.NotFound();
        if (await Locked(t)) return ReadOnlyProject();
        if (!ETags.Matches(version, t.Version)) return ApiErrors.PreconditionFailed();
        if (!ApplyChecklist(t, input.Items)) return ApiErrors.Validation("清单项为空、重复或不属于本待办事项");
        t.UpdatedAt = Now;
        t.Version++;
        await db.SaveChangesAsync();
        return Reply(t, Detail(t));
    }

    private bool ApplyChecklist(TaskItem t, CheckInput[]? items)
    {
        var seen = new HashSet<Guid>();
        if (items == null || items.Any(i => string.IsNullOrWhiteSpace(i?.Content)
            || i.Id is Guid key && (!seen.Add(key) || !t.Checklist.Any(c => c.Id == key))))
            return false;
        t.Checklist.RemoveAll(c => !seen.Contains(c.Id));
        int order = 0;
        foreach (var item in items)
        {
            var row = item.Id == null ? new ChecklistItem { TaskId = t.Id } : t.Checklist.Single(c => c.Id == item.Id);
            row.Content = item.Content!.Trim();
            row.IsChecked = item.IsChecked;
            row.SortOrder = order++;
            if (item.Id == null)
            {
                t.Checklist.Add(row);
                db.Add(row);
            }
        }
        return true;
    }

    public async Task<IResult> Tags(Guid owner) =>
        Results.Ok(new { items = await db.Tags.Where(x => x.OwnerId == owner).OrderBy(x => x.Name).ToListAsync() });

    public async Task<IResult> ChangeTag(Guid owner, Guid? id, TagInput? input, string? version)
    {
        var tag = id == null ? new Tag { OwnerId = owner }
            : await db.Tags.SingleOrDefaultAsync(x => x.OwnerId == owner && x.Id == id);
        if (tag == null) return ApiErrors.NotFound();
        if (id != null && !ETags.Matches(version, tag.Version)) return ApiErrors.PreconditionFailed();
        if (input == null)
        {
            var tasks = await db.Tasks.IgnoreQueryFilters().Where(t => t.OwnerId == owner && t.Tags.Any(x => x.TagId == id))
                .Include(t => t.Tags).ToListAsync();
            foreach (var task in tasks)
            {
                task.Tags.RemoveAll(x => x.TagId == id);
                task.Version++;
                task.UpdatedAt = Now;
            }
            var links = await db.ProjectTags.Where(x => x.OwnerId == owner && x.TagId == id).ToListAsync();
            var projects = links.Select(x => x.ProjectId).ToArray();
            foreach (var project in await db.PersonalProjects.Where(p => p.OwnerId == owner && projects.Contains(p.Id)).ToListAsync())
                project.Version++;
            db.ProjectTags.RemoveRange(links);
            db.Tags.Remove(tag);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }
        var name = input.Name?.Trim();
        if (name is not { Length: > 0 and <= 50 }) return ApiErrors.Validation("标签名须为 1–50 字符");
        if (await db.Tags.AnyAsync(x => x.OwnerId == owner && x.Name == name && x.Id != tag.Id))
            return ApiErrors.Conflict("标签已存在");
        tag.Name = name;
        if (id == null) db.Tags.Add(tag);
        await db.SaveChangesAsync();
        return Reply(tag, tag, id == null ? 201 : 200);
    }

    public async Task<IResult> ProjectTags(Guid owner, Guid id, TagSelection? selection, string? version)
    {
        var p = await db.PersonalProjects.SingleOrDefaultAsync(x => x.OwnerId == owner && x.Id == id);
        if (p == null) return ApiErrors.NotFound();
        var links = await db.ProjectTags.Where(x => x.OwnerId == owner && x.ProjectId == id).ToListAsync();
        if (selection == null) return Reply(p, new { p.Version, tagIds = links.Select(x => x.TagId) });
        if (p.Status != "ACTIVE") return ReadOnlyProject();
        if (!ETags.Matches(version, p.Version)) return ApiErrors.PreconditionFailed();
        var ids = selection.TagIds?.Distinct().ToArray();
        if (ids == null || !await ValidTags(owner, ids)) return ApiErrors.Validation("标签无效");
        db.ProjectTags.RemoveRange(links.Where(x => !ids.Contains(x.TagId)));
        foreach (var key in ids.Except(links.Select(x => x.TagId)))
            db.ProjectTags.Add(new ProjectTag { OwnerId = owner, ProjectId = id, TagId = key });
        p.Version++;
        await db.SaveChangesAsync();
        return Reply(p, new { p.Version, tagIds = ids });
    }
}
