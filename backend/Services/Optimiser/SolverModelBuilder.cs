using Backend.DTOs;
using Backend.Models;
using Backend.Services.NusMods;
using Google.OrTools.Sat;

namespace Backend.Services.Optimiser;

public record Solution(
    long Violations,
    long Score,
    IReadOnlyDictionary<(Guid UserId, string ModuleCode, string LessonType), LessonOption> Assignment
);

/// <summary>
/// Picks a class for every lesson with CP-SAT. Nothing a user asks for can make it fail: clashes,
/// kept times and days off are penalties that outweigh everything else, so the answer is always the
/// best timetable there is, and <see cref="SolutionIssues"/> says what it couldn't avoid.
/// </summary>
public class SolverModelBuilder
{
    // Larger than any sum of the softer scores below
    private const long ViolationWeight = 1_000_000;

    // Per pair of people sharing a class, for each week it runs
    private const long TogetherWeight = 10;
    private const long BalancedWeight = 3;

    // Per half hour outside someone's preferred hours
    private const long HoursWeight = 3;
    private const long LunchWeight = 10;
    private const long CampusDayWeight = 20;
    private const long CompactWeight = 3;
    private const long ConsecutiveWeight = 10;

    // Breaks ties towards the timetable people already have
    private const long MoveWeight = 1;

    private const int DayEnd = 1440;
    private const int FirstHour = 8;
    private const int LastHour = 22;

    private sealed record Choice(LessonInput Lesson, LessonOption Option, BoolVar Var);

    public IReadOnlyList<Solution> Solve(
        IReadOnlyList<ParticipantInput> participants,
        IReadOnlyList<KeptTime> keptTimes,
        SolveFocus focus,
        int maxSolutions,
        double timeLimitSeconds,
        int workers,
        CancellationToken ct = default
    )
    {
        var model = new CpModel();
        var violations = new List<LinearExpr> { LinearExpr.Constant(0) };
        var score = new List<LinearExpr> { LinearExpr.Constant(0) };

        var choices = participants.ToDictionary(p => p.UserId, p => AddChoices(model, p));
        foreach (var participant in participants.Where(p => p.Movable))
        {
            var own = choices[participant.UserId];
            AddClashes(model, own, violations);
            AddKeptTimes(own, keptTimes, violations);
            AddPreferences(model, participant, own, violations, score);
            score.AddRange(
                own.Where(c => c.Option.ClassNo != c.Lesson.CurrentClassNo)
                    .Select(c => LinearExpr.Term(c.Var, -MoveWeight))
            );
        }
        AddSharedClasses(model, participants, choices, focus, score);

        var totalViolations = LinearExpr.Sum(violations);
        var totalScore = LinearExpr.Sum(score);
        model.Maximize(totalScore - ViolationWeight * totalViolations);

        foreach (var choice in choices.Values.SelectMany(c => c))
            model.AddHint(choice.Var, choice.Option.ClassNo == choice.Lesson.CurrentClassNo);

        return Enumerate(
            model,
            [.. choices.SelectMany(kv => kv.Value.Select(c => (UserId: kv.Key, Choice: c)))],
            totalViolations,
            totalScore,
            maxSolutions,
            DateTime.UtcNow.AddSeconds(timeLimitSeconds),
            workers,
            ct
        );
    }

    private static List<Solution> Enumerate(
        CpModel model,
        List<(Guid UserId, Choice Choice)> choices,
        LinearExpr violations,
        LinearExpr score,
        int maxSolutions,
        DateTime deadline,
        int workers,
        CancellationToken ct
    )
    {
        var solutions = new List<Solution>();
        // "core" proves the best answer for a usual room in about a second, against never with the
        // default mix. Rooms too hard for it go back to the mix, which finds alternatives faster
        var strategy = "subsolvers:\"core\",subsolvers:\"default_lp\"";

        while (solutions.Count < maxSolutions)
        {
            var remaining = (deadline - DateTime.UtcNow).TotalSeconds;
            if (solutions.Count > 0 && remaining <= 0)
                break;

            // The best answer gets most of the time, but never all that the alternatives need
            var limit = solutions.Count == 0 ? remaining * 0.6 : remaining / (maxSolutions - solutions.Count);
            // Wall time alone isn't enough: one search step can run for 20 seconds without checking it
            var solver = new CpSolver
            {
                StringParameters = FormattableString.Invariant(
                    $"max_time_in_seconds:{Math.Max(0.5, limit):F2},max_deterministic_time:{Math.Max(1, 2 * limit):F2},random_seed:42,num_search_workers:{workers},{strategy}"
                ),
            };
            using var stop = ct.Register(solver.StopSearch);
            var status = solver.Solve(model);
            ct.ThrowIfCancellationRequested();
            if (status is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible))
                break;
            if (status is CpSolverStatus.Feasible)
                strategy = string.Empty;

            var chosen = choices.Where(c => solver.BooleanValue(c.Choice.Var)).ToList();
            var chosenScore = solver.Value(score);
            model.ClearHints();
            foreach (var (_, choice) in choices)
                model.AddHint(choice.Var, solver.BooleanValue(choice.Var));
            solutions.Add(
                new Solution(
                    solver.Value(violations),
                    chosenScore,
                    chosen.ToDictionary(
                        c => (c.UserId, c.Choice.Lesson.ModuleCode, c.Choice.Lesson.LessonType),
                        c => c.Choice.Option
                    )
                )
            );

            // Alternatives must avoid as much as the best one and come close to its score
            if (solutions.Count == 1)
            {
                model.Add(violations <= solver.Value(violations));
                model.Add(score >= chosenScore - Math.Max(5, Math.Abs(chosenScore) / 5));
            }

            // One class apart hardly reads as another option, so differ by two where that's possible
            var movable = chosen.Where(c => c.Choice.Lesson.Options.Count > 1).ToList();
            if (movable.Count == 0)
                break;
            model.Add(
                LinearExpr.Sum(movable.Select(c => c.Choice.Var))
                    <= movable.Count - Math.Min(2, movable.Count)
            );
        }

        // Cut short, the first search can be beaten by a later one
        return [.. solutions.OrderBy(s => s.Violations).ThenByDescending(s => s.Score)];
    }

    private static List<Choice> AddChoices(CpModel model, ParticipantInput participant)
    {
        var choices = new List<Choice>();
        foreach (var lesson in participant.Lessons)
        {
            var options = lesson
                .Options.Select(o => new Choice(lesson, o, model.NewBoolVar(string.Empty)))
                .ToList();
            model.AddExactlyOne(options.Select(o => o.Var));
            choices.AddRange(options);
        }
        return choices;
    }

    private static void AddClashes(CpModel model, List<Choice> choices, List<LinearExpr> violations)
    {
        var lessons = choices.GroupBy(c => c.Lesson).Select(g => g.ToList()).ToList();
        for (var i = 0; i < lessons.Count; i++)
            for (var j = i + 1; j < lessons.Count; j++)
            {
                var conflicts = lessons[i]
                    .Select(a =>
                        (
                            Choice: a,
                            With: lessons[j]
                                .Where(b => TimetableRules.Clash(a.Option.Sessions, b.Option.Sessions))
                                .Select(b => b.Var)
                                .ToList()
                        )
                    )
                    .Where(c => c.With.Count > 0)
                    .ToList();
                if (conflicts.Count == 0)
                    continue;

                // A lesson takes exactly one class, so summing its classes keeps this one constraint
                // per class instead of one per pair, which the solver bounds far better
                var clash = model.NewBoolVar(string.Empty);
                foreach (var (choice, with) in conflicts)
                    model.Add(choice.Var + LinearExpr.Sum(with) <= 1 + clash);
                // Two classes at once is worse than a class over lunch
                violations.Add(LinearExpr.Term(clash, 2));
            }
    }

    private static void AddKeptTimes(
        List<Choice> choices,
        IReadOnlyList<KeptTime> keptTimes,
        List<LinearExpr> violations
    )
    {
        foreach (var choice in choices)
        {
            var overlaps = keptTimes.Count(k => TimetableRules.Overlaps(choice.Option.Sessions, k));
            if (overlaps > 0)
                violations.Add(LinearExpr.Term(choice.Var, overlaps));
        }
    }

    private static void AddPreferences(
        CpModel model,
        ParticipantInput participant,
        List<Choice> choices,
        List<LinearExpr> violations,
        List<LinearExpr> score
    )
    {
        var preferences = participant.Preferences;

        foreach (var choice in choices)
        {
            var daysOff = choice
                .Option.Sessions.Select(s => s.Day)
                .Distinct()
                .Count(preferences.DaysOff.Contains);
            if (daysOff > 0)
                violations.Add(LinearExpr.Term(choice.Var, daysOff));

            var minutesOutside = choice.Option.Sessions.Sum(s =>
                Math.Max(0, (preferences.EarliestStart ?? 0) - s.StartMin)
                + Math.Max(0, s.EndMin - (preferences.LatestEnd ?? DayEnd))
            );
            if (minutesOutside > 0)
                score.Add(LinearExpr.Term(choice.Var, -HoursWeight * ((minutesOutside + 29) / 30)));
        }

        foreach (var day in Enum.GetValues<WeekDay>())
        {
            var onDay = choices.Where(c => c.Option.Sessions.Any(s => s.Day == day)).ToList();
            if (onDay.Count == 0)
                continue;

            if (preferences.FewerCampusDays)
            {
                var onCampus = model.NewBoolVar(string.Empty);
                foreach (var lesson in onDay.GroupBy(c => c.Lesson))
                    model.Add(LinearExpr.Sum(lesson.Select(c => c.Var)) <= onCampus);
                score.Add(LinearExpr.Term(onCampus, -CampusDayWeight));
            }

            if (preferences.CompactDays)
                AddCompactDay(model, onDay, day, score);

            if (preferences.LunchBreak)
            {
                // Costs something only if every lunch hour is taken
                var missed = model.NewBoolVar(string.Empty);
                var free = TimetableRules
                    .LunchHours.Select(hour => HourIsFree(model, onDay, day, hour))
                    .Append(missed);
                model.AddBoolOr(free);
                score.Add(LinearExpr.Term(missed, -LunchWeight));
            }

            if (preferences.MaxConsecutiveHours is { } maxHours)
            {
                var free = Enumerable
                    .Range(FirstHour, LastHour - FirstHour)
                    .Select(hour => HourIsFree(model, onDay, day, hour))
                    .ToList();
                for (var start = 0; start + maxHours < free.Count; start++)
                {
                    var tooLong = model.NewBoolVar(string.Empty);
                    model.AddBoolOr(free.Skip(start).Take(maxHours + 1).Append(tooLong));
                    score.Add(LinearExpr.Term(tooLong, -ConsecutiveWeight));
                }
            }
        }
    }

    private static void AddCompactDay(
        CpModel model,
        List<Choice> onDay,
        WeekDay day,
        List<LinearExpr> score
    )
    {
        var first = model.NewIntVar(0, DayEnd, string.Empty);
        var last = model.NewIntVar(0, DayEnd, string.Empty);
        foreach (var choice in onDay)
            foreach (var session in choice.Option.Sessions.Where(s => s.Day == day))
            {
                model.Add(first <= session.StartMin).OnlyEnforceIf(choice.Var);
                model.Add(last >= session.EndMin).OnlyEnforceIf(choice.Var);
            }

        var halfHours = model.NewIntVar(0, DayEnd / 30, string.Empty);
        model.Add(30 * halfHours >= last - first);
        score.Add(LinearExpr.Term(halfHours, -CompactWeight));
    }

    private static BoolVar HourIsFree(CpModel model, List<Choice> onDay, WeekDay day, int hour)
    {
        var free = model.NewBoolVar(string.Empty);
        var busy = onDay.Where(c =>
            c.Option.Sessions.Any(s => s.Day == day && s.StartMin < (hour + 1) * 60 && hour * 60 < s.EndMin)
        );
        foreach (var lesson in busy.GroupBy(c => c.Lesson))
            model.Add(LinearExpr.Sum(lesson.Select(c => c.Var)) + free <= 1);
        return free;
    }

    private static void AddSharedClasses(
        CpModel model,
        IReadOnlyList<ParticipantInput> participants,
        Dictionary<Guid, List<Choice>> choices,
        SolveFocus focus,
        List<LinearExpr> score
    )
    {
        var weight = focus == SolveFocus.Together ? TogetherWeight : BalancedWeight;

        for (var i = 0; i < participants.Count; i++)
            for (var j = i + 1; j < participants.Count; j++)
            {
                // Two fixed timetables share whatever they share already
                if (!participants[i].Movable && !participants[j].Movable)
                    continue;

                var theirs = choices[participants[j].UserId]
                    .SelectMany(c => c.Option.ClassNos.Select(no => (Choice: c, ClassNo: no)))
                    .ToDictionary(
                        c => (c.Choice.Lesson.ModuleCode, c.Choice.Lesson.LessonType, c.ClassNo),
                        c => c.Choice
                    );
                foreach (
                    var (mine, classNo) in choices[participants[i].UserId]
                        .SelectMany(c => c.Option.ClassNos.Select(no => (c, no)))
                )
                {
                    var key = (mine.Lesson.ModuleCode, mine.Lesson.LessonType, classNo);
                    if (!theirs.TryGetValue(key, out var other))
                        continue;

                    var shared = model.NewBoolVar(string.Empty);
                    model.AddImplication(shared, mine.Var);
                    model.AddImplication(shared, other.Var);
                    var weeks = mine
                        .Option.Sessions.Where(s => s.ClassNo == classNo)
                        .SelectMany(s => s.Weeks)
                        .Distinct()
                        .Count();
                    score.Add(LinearExpr.Term(shared, weight * weeks));
                }
            }
    }
}
