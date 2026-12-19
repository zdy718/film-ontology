using FilmOS.Application.Common;
using FilmOS.Application.Integrations;
using FilmOS.Application.Narrative;
using FilmOS.Application.Ontology;
using FilmOS.Application.Production;
using FilmOS.Application.Projects;
using Microsoft.Extensions.DependencyInjection;

namespace FilmOS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddFilmOsApplication(this IServiceCollection s)
    {
        s.AddScoped<RequestContext>();
        s.AddScoped<ProjectAccess>();
        s.AddScoped<IProjectAuthorizer>(sp => sp.GetRequiredService<ProjectAccess>());
        s.AddScoped<OntologyWriter>();
        s.AddScoped<Idempotency>();
        s.AddScoped<UserService>();
        s.AddScoped<ProjectService>();
        s.AddScoped<IdeaService>();
        s.AddScoped<StoryEventService>();
        s.AddScoped<SceneService>();
        s.AddScoped<CharacterService>();
        s.AddScoped<SequenceService>();
        s.AddScoped<RelationService>();
        s.AddScoped<NarrativeService>();
        s.AddScoped<CanvasService>();
        s.AddScoped<FountainImportService>();
        s.AddScoped<ExportService>();
        s.AddScoped<ProjectExportService>();
        s.AddScoped<ReconciliationService>();
        s.AddScoped<ObjectDirectory>();
        s.AddScoped<ImpactService>();
        s.AddScoped<ExplorerService>();
        s.AddScoped<ScriptService>();
        s.AddScoped<ShotService>();
        s.AddScoped<EditorialService>();
        s.AddScoped<PlanningService>();
        s.AddScoped<ScheduleService>();
        s.AddScoped<BudgetService>();
        s.AddScoped<SetService>();
        s.AddScoped<PostService>();
        return s;
    }
}
