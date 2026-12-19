using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Narrative;

public sealed record CanvasDto(Guid Id, string Name, bool Personal, IReadOnlyDictionary<string, CanvasNode> Nodes, IReadOnlyList<CanvasFrame> Frames, CanvasViewport Viewport, long Version);

public sealed record SaveCanvasRequest(Dictionary<string, CanvasNode>? Nodes, List<CanvasFrame>? Frames, CanvasViewport? Viewport, long? ExpectedVersion);

/// <summary>Layouts are presentation only: coordinates never alter narrative order or chronology (spec §5).</summary>
public sealed class CanvasService(FilmOsDbContext db, ProjectAccess access, RequestContext ctx)
{
    public async Task<CanvasDto> GetAsync(Guid projectId, bool personal, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var layout = await FindOrCreateAsync(projectId, personal, ct);
        return ToDto(layout);
    }

    public async Task<CanvasDto> SaveAsync(Guid projectId, bool personal, SaveCanvasRequest req, CancellationToken ct)
    {
        // Personal layouts are view preferences: viewers may arrange their own canvas.
        if (personal) await access.ReadAsync(projectId, ct); else await access.WriteAsync(projectId, ct);
        var layout = await FindOrCreateAsync(projectId, personal, ct);
        Guard.ExpectVersion("Canvas", req.ExpectedVersion, layout.Version);
        if (req.Nodes is not null)
        {
            if (req.Nodes.Count > 5000) throw new DomainValidationException("too_many_nodes", "A canvas holds at most 5000 nodes.");
            layout.Nodes = req.Nodes;
        }
        if (req.Frames is not null) layout.Frames = req.Frames;
        if (req.Viewport is not null) layout.Viewport = req.Viewport;
        layout.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return ToDto(layout);
    }

    private async Task<CanvasLayout> FindOrCreateAsync(Guid projectId, bool personal, CancellationToken ct)
    {
        Guid? owner = personal ? ctx.RequireUser() : null;
        var layout = await db.CanvasLayouts.FirstOrDefaultAsync(l => l.ProjectId == projectId && l.OwnerId == owner, ct);
        if (layout is not null) return layout;
        layout = new CanvasLayout { ProjectId = projectId, OwnerId = owner, Name = personal ? "My canvas" : "Main canvas" };
        db.CanvasLayouts.Add(layout);
        await db.SaveChangesAsync(ct);
        return layout;
    }

    private static CanvasDto ToDto(CanvasLayout l) => new(l.Id, l.Name, l.OwnerId is not null, l.Nodes, l.Frames, l.Viewport, l.Version);
}
