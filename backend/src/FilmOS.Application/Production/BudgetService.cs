using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Ontology.Kernel;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Production;

public sealed record BudgetTotals(decimal Subtotal, decimal Contingency, decimal Total, decimal AboveTheLine, decimal BelowTheLine, decimal Committed,
    decimal Actual, decimal Forecast, int UnknownLines, bool Complete);

public sealed record BudgetSummaryDto(Guid Id, string Name, string Kind, Guid? ParentBudgetId, string Status, string Currency, decimal ContingencyPercent,
    Guid? ScheduleVersionId, IReadOnlyList<string> Assumptions, string? Notes, DateTimeOffset? ApprovedAt, BudgetTotals Totals, int LineCount, long Version);

public sealed record BudgetLineDto(Guid Id, string AccountCode, string Department, string Description, decimal Quantity, string Unit, decimal? UnitRate,
    decimal FringePercent, decimal Adjustments, decimal? Estimate, decimal Committed, decimal Actual, decimal? Variance, decimal Forecast, string? Source,
    Guid? ResourceId, string? ResourceName, Guid? SceneId, string? Notes, bool AboveTheLine, int Ordinal, long Version);

public sealed record DepartmentTotalDto(string Department, bool AboveTheLine, decimal Estimate, decimal Committed, decimal Actual, decimal Variance, decimal Forecast, int UnknownLines, int Lines);

public sealed record CostEntryDto(Guid Id, Guid BudgetLineId, string AccountCode, string LineDescription, string Kind, string Vendor, string? Description,
    decimal Amount, DateOnly Date, string Status, string? Reference, long Version);

public sealed record BudgetReportDto(BudgetSummaryDto Budget, IReadOnlyList<DepartmentTotalDto> Departments, IReadOnlyList<BudgetLineDto> Lines,
    IReadOnlyList<CostEntryDto> Costs, IReadOnlyList<string> Warnings);

public sealed record CreateBudgetRequest(string Name, string? Currency, decimal? ContingencyPercent, Guid? ScheduleVersionId, List<string>? Assumptions, string? Notes);

public sealed record UpdateBudgetRequest(string? Name, decimal? ContingencyPercent, Guid? ScheduleVersionId, List<string>? Assumptions, string? Notes,
    BudgetStatus? Status, long? ExpectedVersion);

public sealed record UpsertBudgetLineRequest(string? AccountCode, string? Department, string? Description, decimal? Quantity, string? Unit, decimal? UnitRate,
    decimal? FringePercent, decimal? Adjustments, string? Source, Guid? ResourceId, Guid? SceneId, string? Notes, bool? AboveTheLine, bool ClearRate = false,
    long? ExpectedVersion = null);

public sealed record UpsertCostRequest(Guid? BudgetLineId, CostKind? Kind, string? Vendor, string? Description, decimal? Amount, DateOnly? Date,
    CostStatus? Status, string? Reference, long? ExpectedVersion);

public sealed record LineOverride(Guid LineId, decimal? Quantity, decimal? UnitRate, bool Remove = false);

public sealed record CreateScenarioRequest(string Name, string? Notes, decimal? ContingencyPercent, Guid? ScheduleVersionId, List<LineOverride>? Overrides,
    List<string>? Assumptions);

public sealed record DerivedChange(Guid LineId, string AccountCode, string Description, decimal OldQuantity, decimal NewQuantity, string Basis);

public sealed record DeriveResult(bool Applied, IReadOnlyList<DerivedChange> Changes, IReadOnlyList<string> Notes);

public sealed record LineComparison(string AccountCode, string Description, string Department, decimal? EstimateA, decimal? EstimateB, decimal? Delta, string Change);

public sealed record DepartmentDelta(string Department, decimal EstimateA, decimal EstimateB, decimal? Delta);

public sealed record BudgetComparisonDto(BudgetSummaryDto A, BudgetSummaryDto B, decimal? TotalDelta, bool Comparable, IReadOnlyList<DepartmentDelta> Departments,
    IReadOnlyList<LineComparison> Lines, string? NonComparableReason = null);

/// <summary>
/// Budget Manager (spec §21): planning estimates with traceable arithmetic, not accounting. Unknown rates stay unknown;
/// scenarios never change the baseline; finance data needs at least the Editor role.
/// </summary>
public sealed class BudgetService(OntologyWriter w, ProjectAccess access, ScheduleService schedules)
{
    private FilmOsDbContext Db => w.Db;

    /// <summary>line_estimate = quantity × unit_rate × (1 + fringe) + adjustments, rounded half away from zero to cents.</summary>
    public static decimal? Estimate(BudgetLine l) =>
        l.UnitRate is { } rate ? Math.Round(l.Quantity * rate * (1 + l.FringePercent / 100m) + l.Adjustments, 2, MidpointRounding.AwayFromZero) : null;

    public async Task<IReadOnlyList<BudgetSummaryDto>> ListAsync(Guid projectId, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var budgets = await Db.Budgets.AsNoTracking().Where(b => b.ProjectId == projectId).OrderBy(b => b.Kind).ThenBy(b => b.CreatedAt).ToListAsync(ct);
        var result = new List<BudgetSummaryDto>();
        foreach (var b in budgets) result.Add((await ComputeAsync(b, ct)).Budget);
        return result;
    }

    public async Task<BudgetReportDto> ReportAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var b = await Db.Budgets.AsNoTracking().GetAsync(projectId, id, "Budget", ct);
        return await ComputeAsync(b, ct);
    }

    public async Task<BudgetReportDto> CreateAsync(Guid projectId, CreateBudgetRequest req, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var b = new Budget
        {
            ProjectId = projectId, Name = Guard.Required(req.Name, "name", 200), Currency = PlanningService.NormalizeCurrency(req.Currency ?? "USD"),
            ContingencyPercent = ValidPercent(req.ContingencyPercent ?? 10m, "contingencyPercent"), Assumptions = Clean(req.Assumptions), Notes = Guard.Optional(req.Notes, "notes", 4000),
        };
        if (req.ScheduleVersionId is { } sid) { await Db.ScheduleVersions.AsNoTracking().GetAsync(projectId, sid, "Schedule", ct); b.ScheduleVersionId = sid; }
        Db.Budgets.Add(b);
        w.Audit(projectId, "budget.created", null, null, new { budgetId = b.Id, b.Name });
        await w.SaveAsync(ct);
        return await ReportAsync(projectId, b.Id, ct);
    }

    public async Task<BudgetReportDto> UpdateAsync(Guid projectId, Guid id, UpdateBudgetRequest req, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var b = await Db.Budgets.GetAsync(projectId, id, "Budget", ct);
        Guard.ExpectVersion("Budget", req.ExpectedVersion, b.Version);
        var editingPlan = req.Name is not null || req.ContingencyPercent is not null || req.ScheduleVersionId is not null || req.Assumptions is not null;
        if (editingPlan && b.Status != BudgetStatus.Draft) throw new ConflictException("budget_locked", "An approved budget is a baseline. Create a scenario to explore changes.");
        if (req.Name is not null) b.Name = Guard.Required(req.Name, "name", 200);
        if (req.ContingencyPercent is { } c) b.ContingencyPercent = ValidPercent(c, "contingencyPercent");
        if (req.ScheduleVersionId is { } sid) { await Db.ScheduleVersions.AsNoTracking().GetAsync(projectId, sid, "Schedule", ct); b.ScheduleVersionId = sid; }
        if (req.Assumptions is not null) b.Assumptions = Clean(req.Assumptions);
        if (req.Notes is not null) b.Notes = Guard.Optional(req.Notes, "notes", 4000);
        if (req.Status is { } st && st != b.Status)
        {
            if (st == BudgetStatus.Approved)
            {
                if (b.Kind == BudgetKind.Scenario) throw new DomainValidationException("scenario_not_approvable", "Scenarios are comparisons, not budgets: they cannot be approved.");
                var report = await ComputeAsync(b, ct);
                if (!report.Budget.Totals.Complete)
                    throw new DomainValidationException("budget_incomplete", $"{report.Budget.Totals.UnknownLines} line(s) have unknown rates. An incomplete budget cannot be approved.");
                b.ApprovedAt = w.Now;
                w.Emit("BudgetApproved", projectId, b.Id, b.Version + 1, new { total = report.Budget.Totals.Total, currency = b.Currency });
            }
            b.Status = st;
        }
        w.Audit(projectId, "budget.updated", null, null, new { budgetId = id, req.Name, req.Status, req.ContingencyPercent });
        await w.SaveAsync(ct);
        return await ReportAsync(projectId, id, ct);
    }

    // ---------- Lines ----------
    public async Task<BudgetReportDto> AddLineAsync(Guid projectId, Guid budgetId, UpsertBudgetLineRequest req, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var b = await DraftAsync(projectId, budgetId, ct);
        var max = await Db.BudgetLines.Where(l => l.BudgetId == budgetId).Select(l => (int?)l.Ordinal).MaxAsync(ct) ?? 0;
        var line = new BudgetLine { ProjectId = projectId, BudgetId = b.Id, Ordinal = max + 1 };
        await ApplyLineAsync(projectId, line, req, isNew: true, ct);
        Db.BudgetLines.Add(line);
        w.Audit(projectId, "budget.line_added", null, null, new { budgetId, line.AccountCode, line.Description });
        await w.SaveAsync(ct);
        return await ReportAsync(projectId, budgetId, ct);
    }

    public async Task<BudgetReportDto> UpdateLineAsync(Guid projectId, Guid budgetId, Guid lineId, UpsertBudgetLineRequest req, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        await DraftAsync(projectId, budgetId, ct);
        var line = await Db.BudgetLines.FirstOrDefaultAsync(l => l.BudgetId == budgetId && l.Id == lineId, ct) ?? throw new NotFoundException("Budget line", lineId);
        Guard.ExpectVersion("Budget line", req.ExpectedVersion, line.Version);
        await ApplyLineAsync(projectId, line, req, isNew: false, ct);
        w.Audit(projectId, "budget.line_updated", null, null, new { budgetId, lineId, req.Quantity, rateChanged = req.UnitRate is not null || req.ClearRate });
        await w.SaveAsync(ct);
        return await ReportAsync(projectId, budgetId, ct);
    }

    public async Task<BudgetReportDto> DeleteLineAsync(Guid projectId, Guid budgetId, Guid lineId, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        await DraftAsync(projectId, budgetId, ct);
        var line = await Db.BudgetLines.FirstOrDefaultAsync(l => l.BudgetId == budgetId && l.Id == lineId, ct) ?? throw new NotFoundException("Budget line", lineId);
        if (await Db.CostEntries.AnyAsync(c => c.BudgetLineId == lineId && c.Status != CostStatus.Void, ct))
            throw new ConflictException("line_has_costs", "This line has commitments or actuals. Void them before deleting the line.");
        Db.BudgetLines.Remove(line);
        w.Audit(projectId, "budget.line_removed", null, null, new { budgetId, lineId, line.AccountCode });
        await w.SaveAsync(ct);
        return await ReportAsync(projectId, budgetId, ct);
    }

    private async Task ApplyLineAsync(Guid projectId, BudgetLine l, UpsertBudgetLineRequest req, bool isNew, CancellationToken ct)
    {
        if (req.AccountCode is not null || isNew) l.AccountCode = Guard.Required(req.AccountCode ?? l.AccountCode, "accountCode", 16);
        if (req.Department is not null || isNew) l.Department = Guard.Required(req.Department ?? l.Department, "department", 100);
        if (req.Description is not null || isNew) l.Description = Guard.Required(req.Description ?? l.Description, "description", 500);
        if (req.Quantity is { } q) l.Quantity = q >= 0 ? q : throw new DomainValidationException("invalid_quantity", "Quantity cannot be negative.");
        if (req.Unit is not null) l.Unit = Guard.Required(req.Unit, "unit", 32);
        if (req.ClearRate) l.UnitRate = null;
        else if (req.UnitRate is { } r) l.UnitRate = r >= 0 ? r : throw new DomainValidationException("invalid_rate", "Rates cannot be negative.");
        if (req.FringePercent is { } f) l.FringePercent = ValidPercent(f, "fringePercent");
        if (req.Adjustments is { } a) l.Adjustments = a;
        if (req.Source is not null) l.Source = Guard.Optional(req.Source, "source", 200);
        if (req.Notes is not null) l.Notes = Guard.Optional(req.Notes, "notes", 2000);
        if (req.AboveTheLine is not null) l.AboveTheLine = req.AboveTheLine.Value;
        if (req.ResourceId is { } rid) { await Db.Resources.AsNoTracking().GetAsync(projectId, rid, "Resource", ct); l.ResourceId = rid; }
        if (req.SceneId is { } sid) { await Db.Scenes.AsNoTracking().GetAsync(projectId, sid, "Scene", ct); l.SceneId = sid; }
    }

    // ---------- Costs ----------
    public async Task<BudgetReportDto> AddCostAsync(Guid projectId, Guid budgetId, UpsertCostRequest req, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var b = await Db.Budgets.AsNoTracking().GetAsync(projectId, budgetId, "Budget", ct);
        if (b.Kind == BudgetKind.Scenario) throw new DomainValidationException("scenario_costs", "Commitments and actuals are recorded against the baseline, not a scenario.");
        var lineId = req.BudgetLineId ?? throw new DomainValidationException("line_required", "Choose the budget line this cost belongs to.");
        if (!await Db.BudgetLines.AnyAsync(l => l.BudgetId == budgetId && l.Id == lineId, ct)) throw new NotFoundException("Budget line", lineId);
        var c = new CostEntry
        {
            ProjectId = projectId, BudgetId = budgetId, BudgetLineId = lineId,
            Kind = req.Kind ?? throw new DomainValidationException("kind_required", "Choose commitment or actual."),
            Vendor = Guard.Required(req.Vendor, "vendor", 200), Description = Guard.Optional(req.Description, "description", 500),
            Amount = req.Amount is >= 0 ? Math.Round(req.Amount.Value, 2, MidpointRounding.AwayFromZero) : throw new DomainValidationException("invalid_amount", "Amount must be zero or more."),
            Date = req.Date ?? DateOnly.FromDateTime(w.Now.UtcDateTime), Status = req.Status ?? CostStatus.Pending, Reference = Guard.Optional(req.Reference, "reference", 100),
        };
        Db.CostEntries.Add(c);
        w.Audit(projectId, "budget.cost_recorded", null, null, new { budgetId, lineId, c.Kind, c.Vendor, c.Reference });
        w.Emit("CostRecorded", projectId, c.Id, c.Version, new { budgetId, kind = c.Kind.ToString() });
        await w.SaveAsync(ct);
        return await ReportAsync(projectId, budgetId, ct);
    }

    public async Task<BudgetReportDto> UpdateCostAsync(Guid projectId, Guid budgetId, Guid costId, UpsertCostRequest req, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var c = await Db.CostEntries.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.BudgetId == budgetId && x.Id == costId, ct) ?? throw new NotFoundException("Cost entry", costId);
        Guard.ExpectVersion("Cost entry", req.ExpectedVersion, c.Version);
        if (req.Vendor is not null) c.Vendor = Guard.Required(req.Vendor, "vendor", 200);
        if (req.Description is not null) c.Description = Guard.Optional(req.Description, "description", 500);
        if (req.Amount is { } a) c.Amount = a >= 0 ? Math.Round(a, 2, MidpointRounding.AwayFromZero) : throw new DomainValidationException("invalid_amount", "Amount must be zero or more.");
        if (req.Date is { } d) c.Date = d;
        if (req.Status is not null) c.Status = req.Status.Value;
        if (req.Reference is not null) c.Reference = Guard.Optional(req.Reference, "reference", 100);
        if (req.Kind is not null) c.Kind = req.Kind.Value;
        w.Audit(projectId, "budget.cost_updated", null, null, new { budgetId, costId, req.Status });
        await w.SaveAsync(ct);
        return await ReportAsync(projectId, budgetId, ct);
    }

    // ---------- Scenarios and comparison ----------
    public async Task<BudgetReportDto> CreateScenarioAsync(Guid projectId, Guid baseId, CreateScenarioRequest req, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var src = await Db.Budgets.AsNoTracking().GetAsync(projectId, baseId, "Budget", ct);
        var s = new Budget
        {
            ProjectId = projectId, Name = Guard.Required(req.Name, "name", 200), Kind = BudgetKind.Scenario, ParentBudgetId = src.Id, Currency = src.Currency,
            ContingencyPercent = req.ContingencyPercent is { } c ? ValidPercent(c, "contingencyPercent") : src.ContingencyPercent,
            ScheduleVersionId = req.ScheduleVersionId ?? src.ScheduleVersionId, Assumptions = [.. src.Assumptions, .. Clean(req.Assumptions)],
            Notes = Guard.Optional(req.Notes, "notes", 4000),
        };
        if (req.ScheduleVersionId is { } sid) await Db.ScheduleVersions.AsNoTracking().GetAsync(projectId, sid, "Schedule", ct);
        Db.Budgets.Add(s);
        var overrides = (req.Overrides ?? []).ToDictionary(o => o.LineId);
        foreach (var l in await Db.BudgetLines.AsNoTracking().Where(l => l.BudgetId == baseId).ToListAsync(ct))
        {
            if (overrides.TryGetValue(l.Id, out var o))
            {
                if (o.Remove) continue;
                if (o.Quantity is { } q) l.Quantity = q >= 0 ? q : throw new DomainValidationException("invalid_quantity", "Quantity cannot be negative.");
                if (o.UnitRate is { } r) l.UnitRate = r >= 0 ? r : throw new DomainValidationException("invalid_rate", "Rates cannot be negative.");
            }
            l.Id = Ids.New();
            l.BudgetId = s.Id;
            l.Version = 1;
            Db.BudgetLines.Add(l);
        }
        w.Audit(projectId, "budget.scenario_created", null, null, new { from = baseId, scenarioId = s.Id, overrides = overrides.Count });
        await w.SaveAsync(ct);
        return await ReportAsync(projectId, s.Id, ct);
    }

    public async Task<BudgetComparisonDto> CompareAsync(Guid projectId, Guid a, Guid b, CancellationToken ct)
    {
        var ra = await ReportAsync(projectId, a, ct);
        var rb = await ReportAsync(projectId, b, ct);
        var sameCurrency = ra.Budget.Currency == rb.Budget.Currency;
        var lines = new List<LineComparison>();
        var remainingB = new List<BudgetLineDto>(rb.Lines);
        var matched = new Dictionary<BudgetLineDto, BudgetLineDto>(ReferenceEqualityComparer.Instance);

        // Match in passes, strongest evidence first, so a loose rule can never claim a line that a stricter rule needs.
        // 1. Same account code and description.
        foreach (var la in ra.Lines)
            Claim(la, lb => lb.AccountCode == la.AccountCode && string.Equals(lb.Description, la.Description, StringComparison.OrdinalIgnoreCase));
        // 2. Same account code and the same booked resource (e.g. a renamed cast line).
        foreach (var la in ra.Lines.Where(l => !matched.ContainsKey(l) && l.ResourceId is not null))
            Claim(la, lb => lb.AccountCode == la.AccountCode && lb.ResourceId == la.ResourceId);
        // 3. A single leftover line on each side with the same account code and department (e.g. a reworded description).
        var leftoverA = ra.Lines.Where(l => !matched.ContainsKey(l)).ToList();
        foreach (var la in leftoverA)
        {
            bool Same(BudgetLineDto x) => x.AccountCode == la.AccountCode && x.Department == la.Department;
            if (leftoverA.Count(Same) != 1) continue;
            var candidates = remainingB.Where(Same).ToList();
            if (candidates.Count == 1) Claim(la, lb => ReferenceEquals(lb, candidates[0]));
        }

        void Claim(BudgetLineDto la, Predicate<BudgetLineDto> rule)
        {
            var idx = remainingB.FindIndex(rule);
            if (idx < 0) return;
            matched[la] = remainingB[idx];
            remainingB.RemoveAt(idx);
        }

        foreach (var la in ra.Lines)
        {
            if (matched.TryGetValue(la, out var lb))
            {
                var delta = sameCurrency && la.Estimate is { } x && lb.Estimate is { } y ? y - x : (decimal?)null;
                var unchanged = sameCurrency && la.Estimate == lb.Estimate && la.Quantity == lb.Quantity && la.UnitRate == lb.UnitRate;
                lines.Add(new LineComparison(la.AccountCode, lb.Description, la.Department, la.Estimate, lb.Estimate, delta, unchanged ? "same" : "changed"));
            }
            else lines.Add(new LineComparison(la.AccountCode, la.Description, la.Department, la.Estimate, null, sameCurrency && la.Estimate is { } e ? -e : null, "removed"));
        }
        foreach (var lb in remainingB)
            lines.Add(new LineComparison(lb.AccountCode, lb.Description, lb.Department, null, lb.Estimate, sameCurrency ? lb.Estimate : null, "added"));
        var depts = ra.Departments.Select(d => d.Department).Union(rb.Departments.Select(d => d.Department)).Select(dep =>
        {
            var ea = ra.Departments.FirstOrDefault(d => d.Department == dep)?.Estimate ?? 0;
            var eb = rb.Departments.FirstOrDefault(d => d.Department == dep)?.Estimate ?? 0;
            return new DepartmentDelta(dep, ea, eb, sameCurrency ? eb - ea : (decimal?)null);
        }).OrderBy(d => d.Department).ToList();
        var complete = ra.Budget.Totals.Complete && rb.Budget.Totals.Complete;
        var reason = !sameCurrency ? "currency_mismatch" : !complete ? "unknown_rates" : null;
        return new BudgetComparisonDto(ra.Budget, rb.Budget, sameCurrency ? rb.Budget.Totals.Total - ra.Budget.Totals.Total : (decimal?)null,
            sameCurrency && complete, depts, lines.OrderBy(l => l.AccountCode).ToList(), reason);
    }

    /// <summary>
    /// Recompute day-based quantities from the linked schedule: resource-linked lines with unit "day" take that resource's
    /// scheduled work days; unlinked "shoot day" lines take the schedule's day count. Preview unless <paramref name="apply"/>.
    /// </summary>
    public async Task<DeriveResult> DeriveFromScheduleAsync(Guid projectId, Guid budgetId, bool apply, CancellationToken ct)
    {
        await RequireFinanceAsync(projectId, ct);
        var b = await Db.Budgets.GetAsync(projectId, budgetId, "Budget", ct);
        if (b.ScheduleVersionId is not { } sid) throw new DomainValidationException("no_schedule", "Link this budget to a schedule version first.");
        if (apply && b.Status != BudgetStatus.Draft) throw new ConflictException("budget_locked", "An approved budget is a baseline. Create a scenario to apply schedule changes.");
        var (resourceDays, totalDays) = await schedules.ResourceDaysAsync(projectId, sid, ct);
        var lines = await Db.BudgetLines.Where(l => l.BudgetId == budgetId).ToListAsync(ct);
        var changes = new List<DerivedChange>();
        var notes = new List<string>();
        foreach (var l in lines)
        {
            var unit = l.Unit.Trim().ToLowerInvariant();
            decimal? newQty = null;
            string basis = "";
            if (l.ResourceId is { } rid && unit is "day" or "days")
            {
                newQty = resourceDays.GetValueOrDefault(rid);
                basis = "scheduled work days for the linked resource";
                if (newQty == 0) notes.Add($"{l.AccountCode} {l.Description}: the linked resource has no scheduled days; quantity would be 0.");
            }
            else if (l.ResourceId is null && unit is "shoot day" or "shoot days")
            {
                newQty = totalDays;
                basis = "shooting days in the schedule";
            }
            if (newQty is { } q && q != l.Quantity)
            {
                changes.Add(new DerivedChange(l.Id, l.AccountCode, l.Description, l.Quantity, q, basis));
                if (apply) l.Quantity = q;
            }
        }
        if (apply && changes.Count > 0)
        {
            w.Audit(projectId, "budget.derived_from_schedule", null, null, new { budgetId, scheduleId = sid, changes = changes.Count });
            await w.SaveAsync(ct);
        }
        return new DeriveResult(apply && changes.Count > 0, changes, notes);
    }

    public async Task<string> CsvAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var r = await ReportAsync(projectId, id, ct);
        var rows = new List<IEnumerable<object?>> { new object?[] { "Account", "Department", "Description", "Qty", "Unit", "Rate", "Fringe %", "Adjustments", "Estimate", "Committed", "Actual", "Variance", "Forecast", "Source" } };
        rows.AddRange(r.Lines.Select(l => new object?[] { l.AccountCode, l.Department, l.Description, l.Quantity, l.Unit, l.UnitRate?.ToString() ?? "UNKNOWN", l.FringePercent,
            l.Adjustments, l.Estimate?.ToString() ?? "UNKNOWN", l.Committed, l.Actual, l.Variance, l.Forecast, l.Source }));
        var t = r.Budget.Totals;
        rows.Add([]);
        rows.Add(new object?[] { "", "", "Subtotal", "", "", "", "", "", t.Subtotal });
        rows.Add(new object?[] { "", "", $"Contingency ({r.Budget.ContingencyPercent}%)", "", "", "", "", "", t.Contingency });
        rows.Add(new object?[] { "", "", t.Complete ? "Total" : $"Total (INCOMPLETE: {t.UnknownLines} unknown rate(s))", "", "", "", "", "", t.Total });
        return ProjectQuery.Csv(rows);
    }

    // ---------- computation ----------
    private async Task<BudgetReportDto> ComputeAsync(Budget b, CancellationToken ct)
    {
        var lines = await Db.BudgetLines.AsNoTracking().Where(l => l.BudgetId == b.Id).OrderBy(l => l.AccountCode).ThenBy(l => l.Ordinal).ToListAsync(ct);
        var costs = await Db.CostEntries.AsNoTracking().Where(c => c.BudgetId == b.Id).OrderByDescending(c => c.Date).ToListAsync(ct);
        var resIds = lines.Where(l => l.ResourceId is not null).Select(l => l.ResourceId!.Value).Distinct().ToList();
        var resources = await Db.Resources.AsNoTracking().Where(r => resIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Name, ct);
        var live = costs.Where(c => c.Status != CostStatus.Void).ToList();
        var lineDtos = lines.Select(l =>
        {
            var est = Estimate(l);
            var committed = live.Where(c => c.BudgetLineId == l.Id && c.Kind == CostKind.Commitment).Sum(c => c.Amount);
            var actual = live.Where(c => c.BudgetLineId == l.Id && c.Kind == CostKind.Actual).Sum(c => c.Amount);
            // forecast_at_completion = actual + estimate_to_complete, where the remaining cost is at least what is already committed.
            var forecast = Math.Max(Math.Max(est ?? 0, committed), actual);
            return new BudgetLineDto(l.Id, l.AccountCode, l.Department, l.Description, l.Quantity, l.Unit, l.UnitRate, l.FringePercent, l.Adjustments, est,
                committed, actual, est is { } e ? actual - e : null, forecast, l.Source, l.ResourceId, l.ResourceId is { } r ? resources.GetValueOrDefault(r) : null,
                l.SceneId, l.Notes, l.AboveTheLine, l.Ordinal, l.Version);
        }).ToList();
        var depts = lineDtos.GroupBy(l => l.Department).Select(g => new DepartmentTotalDto(g.Key, g.Any(x => x.AboveTheLine),
            g.Sum(x => x.Estimate ?? 0), g.Sum(x => x.Committed), g.Sum(x => x.Actual), g.Sum(x => x.Variance ?? 0), g.Sum(x => x.Forecast),
            g.Count(x => x.Estimate is null), g.Count())).OrderBy(d => lineDtos.First(l => l.Department == d.Department).AccountCode).ToList();
        var subtotal = lineDtos.Sum(l => l.Estimate ?? 0);
        var contingency = Math.Round(subtotal * b.ContingencyPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var unknown = lineDtos.Count(l => l.Estimate is null);
        var totals = new BudgetTotals(subtotal, contingency, subtotal + contingency, lineDtos.Where(l => l.AboveTheLine).Sum(l => l.Estimate ?? 0),
            lineDtos.Where(l => !l.AboveTheLine).Sum(l => l.Estimate ?? 0), lineDtos.Sum(l => l.Committed), lineDtos.Sum(l => l.Actual),
            lineDtos.Sum(l => l.Forecast) + contingency, unknown, unknown == 0);
        var warnings = new List<string>();
        if (unknown > 0) warnings.Add($"{unknown} line(s) have unknown rates. Totals exclude them and are marked incomplete; they are not zero-cost.");
        if (b.Kind == BudgetKind.Scenario) warnings.Add("This is a scenario for comparison. It is not an approved budget.");
        foreach (var l in lineDtos.Where(l => l.Estimate is { } e && l.Committed > e))
            warnings.Add($"{l.AccountCode} {l.Description}: commitments exceed the estimate by {l.Committed - l.Estimate:0.00} {b.Currency}.");
        var summary = new BudgetSummaryDto(b.Id, b.Name, b.Kind.ToString(), b.ParentBudgetId, b.Status.ToString(), b.Currency, b.ContingencyPercent, b.ScheduleVersionId,
            b.Assumptions, b.Notes, b.ApprovedAt, totals, lines.Count, b.Version);
        var lineById = lines.ToDictionary(l => l.Id);
        var costDtos = costs.Select(c => new CostEntryDto(c.Id, c.BudgetLineId, lineById.GetValueOrDefault(c.BudgetLineId)?.AccountCode ?? "?",
            lineById.GetValueOrDefault(c.BudgetLineId)?.Description ?? "?", c.Kind.ToString(), c.Vendor, c.Description, c.Amount, c.Date, c.Status.ToString(), c.Reference, c.Version)).ToList();
        return new BudgetReportDto(summary, depts, lineDtos, costDtos, warnings);
    }

    private Task RequireFinanceAsync(Guid projectId, CancellationToken ct) => access.WriteAsync(projectId, ct);

    private async Task<Budget> DraftAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var b = await Db.Budgets.GetAsync(projectId, id, "Budget", ct);
        if (b.Status != BudgetStatus.Draft) throw new ConflictException("budget_locked", "An approved budget is a baseline. Create a scenario to explore changes.");
        return b;
    }

    private static decimal ValidPercent(decimal p, string field) =>
        p is >= 0 and <= 100 ? p : throw new DomainValidationException("invalid_percent", $"{field} must be between 0 and 100.");

    private static List<string> Clean(List<string>? items) =>
        (items ?? []).Select(a => a.Trim()).Where(a => a.Length > 0).Select(a => a.Length > 500 ? a[..500] : a).Take(50).ToList();
}
