using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Rooms;
using Furniture.Core.Sections;

namespace Furniture.Core.Editing;

/// <summary>
/// Owns the project being edited: its designs, the standards they share, and the room. Commands are the only way to
/// change it, so every change can be undone. History holds immutable states of the whole project; undo restores a state,
/// including its part IDs, instead of recalculating it. One design is the current one, which cabinet commands change;
/// choosing it is not a change of the project.
/// </summary>
public sealed class CabinetDocument
{
    private sealed record DesignState(Design Design, IReadOnlyList<Part> Parts);

    private sealed record State(IReadOnlyList<DesignState> Designs, WorkshopStandards Standards, Room? Room)
    {
        public DesignState? Find(DesignId id) => Designs.FirstOrDefault(d => d.Design.Id == id);
    }

    private readonly Stack<State> _undo = new();
    private readonly Stack<State> _redo = new();

    /// <summary>IDs a recalculation may use. In a group, it also remembers parts that were removed meanwhile.</summary>
    private readonly Dictionary<PartSlot, PartId> _knownIds = [];

    private State _state;
    private DesignId _current;

    /// <summary>State when the open group began, or null if no group is open.</summary>
    private State? _groupStart;

    /// <summary>A project with one design.</summary>
    /// <exception cref="ArgumentException">The cabinet cannot be built with these parameters.</exception>
    /// <param name="partIds">The IDs of an existing cabinet. By default every part is new.</param>
    public CabinetDocument(
        CabinetParameters parameters, WorkshopStandards standards,
        IReadOnlyDictionary<PartSlot, PartId>? partIds = null, string name = DefaultName)
        : this([(new Design(DesignId.New(), name, parameters), partIds)], standards, null)
    {
    }

    /// <summary>A project with several designs and a room. The first design is the current one.</summary>
    /// <exception cref="ArgumentException">A cabinet cannot be built, or the room is not valid.</exception>
    public CabinetDocument(
        IReadOnlyList<(Design Design, IReadOnlyDictionary<PartSlot, PartId>? PartIds)> designs, WorkshopStandards standards,
        Room? room)
    {
        if (designs.Count == 0) throw new ArgumentException("A project needs a design.", nameof(designs));
        var states = designs.Select(d => new DesignState(d.Design, CabinetBuilder.Build(d.Design.Parameters, standards,
            d.PartIds is null ? null : slot => d.PartIds[slot]))).ToList();
        _state = new State(states, standards, room);
        if (room is not null && RoomValidator.Validate(room, states.Select(s => s.Design.Id).ToList()) is { } error)
            throw new ArgumentException($"The room is not valid: {error}", nameof(room));
        _current = states[0].Design.Id;
    }

    public const string DefaultName = "Cabinet 1";

    /// <summary>Raised after the project has changed, or another design became the current one.</summary>
    public event EventHandler? Changed;

    public WorkshopStandards Standards => _state.Standards;

    /// <summary>The current design.</summary>
    public Design Design => Current.Design;

    public CabinetParameters Parameters => Current.Design.Parameters;

    public IReadOnlyList<Part> Parts => Current.Parts;

    public Room? Room => _state.Room;

    /// <summary>All designs, in their order.</summary>
    public IReadOnlyList<Design> Designs => _state.Designs.Select(d => d.Design).ToList();

    /// <summary>The parts of any design.</summary>
    public IReadOnlyList<Part> PartsOf(DesignId design) =>
        _state.Find(design)?.Parts ?? throw new ArgumentException("No such design.", nameof(design));

    private DesignState Current => _state.Find(_current)!;

    /// <summary>
    /// Identifies the current state. Undo and redo return to the same object, so it tells whether a state was saved.
    /// </summary>
    public object CurrentState => _state;

    public bool IsGrouping => _groupStart is not null;

    public bool CanUndo => _undo.Count > 0 || GroupHasChanges;

    public bool CanRedo => _redo.Count > 0 && !GroupHasChanges;

    private bool GroupHasChanges => _groupStart is not null && !Same(_groupStart, _state);

    /// <summary>Makes another design the current one. Not a change of the project, so it cannot be undone.</summary>
    public CabinetError? Select(DesignId design)
    {
        if (_state.Find(design) is null) return CabinetError.DesignNotFound;
        if (design == _current) return null;
        EndGroup();
        _current = design;
        ResetKnownIds();
        Changed?.Invoke(this, EventArgs.Empty);
        return null;
    }

    /// <summary>Returns why the change is not possible, or null if it was made. It changes the current design.</summary>
    public CabinetError? Execute(ICabinetCommand command)
    {
        var start = _groupStart ?? _state;
        var design = start.Find(_current) ?? Current;
        return Change(() =>
        {
            var next = command.Apply(design.Design.Parameters, start.Standards);
            return start with { Designs = Replace(start, design.Design with { Parameters = next }) };
        });
    }

    /// <summary>
    /// Returns why the change is not possible, or null if it was made. The standards are those of every design. A part
    /// with a material of its own that no longer has the right thickness returns to the default material.
    /// </summary>
    public CabinetError? Execute(SetStandards command)
    {
        var start = _groupStart ?? _state;
        return Change(() =>
        {
            if (!StandardsValidator.IsValid(command.Standards))
                throw new CabinetCommandException(CabinetError.StandardInvalid);

            var designs = new List<DesignState>();
            foreach (var d in start.Designs)
            {
                var parameters = d.Design.Parameters with { Overrides = PartOverrides.Empty };
                if (CabinetValidator.Validate(parameters, command.Standards) is { } error)
                    throw new CabinetCommandException(error);

                var ids = d.Parts.ToDictionary(p => p.Slot, p => p.Id);
                var overrides = d.Design.Parameters.Overrides;
                foreach (var part in CabinetBuilder.Build(parameters, command.Standards,
                    slot => ids.TryGetValue(slot, out var id) ? id : PartId.New()))
                {
                    var change = overrides[part.Id];
                    if (change.Material is { } material && material.Thickness != part.Material.Thickness)
                        overrides = overrides.With(part.Id, change with { Material = null });
                }

                designs.Add(d with { Design = d.Design with { Parameters = d.Design.Parameters with { Overrides = overrides } } });
            }

            return new State(designs, command.Standards, start.Room);
        });
    }

    /// <summary>Returns why the change of the room is not possible, or null if it was made.</summary>
    public CabinetError? Execute(IRoomCommand command)
    {
        var start = _groupStart ?? _state;
        return Change(() => start with { Room = command.Apply(start.Room) });
    }

    /// <summary>Adds a design of a cabinet, which becomes the current one.</summary>
    public CabinetError? AddDesign(Design design)
    {
        var start = _groupStart ?? _state;
        if (start.Find(design.Id) is not null) return CabinetError.DesignNameInvalid;
        var error = Change(() => start with { Designs = [.. start.Designs, new DesignState(design, [])] });
        if (error is null) Select(design.Id);
        return error;
    }

    public CabinetError? RenameDesign(DesignId design, string name)
    {
        var start = _groupStart ?? _state;
        if (start.Find(design) is not { } d) return CabinetError.DesignNotFound;
        return Change(() => start with { Designs = Replace(start, d.Design with { Name = name }) });
    }

    /// <summary>Removes a design that is not in the room. Another design becomes the current one.</summary>
    public CabinetError? RemoveDesign(DesignId design)
    {
        var start = _groupStart ?? _state;
        if (start.Find(design) is null) return CabinetError.DesignNotFound;
        if (start.Designs.Count == 1) return CabinetError.LastDesign;
        if (start.Room?.Instances.Any(i => i.Design == design) == true) return CabinetError.DesignInUse;
        var next = start.Designs.First(d => d.Design.Id != design).Design.Id;
        if (_current == design) Select(next);
        return Change(() => start with { Designs = start.Designs.Where(d => d.Design.Id != design).ToList() });
    }

    /// <summary>
    /// A copy of a design with new part IDs, which becomes the current one. With an instance, the instance shows the
    /// copy from then on ("make unique"), in the same undo step.
    /// </summary>
    public CabinetError? CopyDesign(DesignId design, DesignId copy, string name, RoomItemId? instance = null)
    {
        var start = _groupStart ?? _state;
        if (start.Find(design) is not { } d) return CabinetError.DesignNotFound;
        if (instance is { } id && start.Room?.Instances.Any(i => i.Id == id) != true) return CabinetError.RoomItemNotFound;
        var error = Change(() =>
        {
            var room = start.Room;
            if (instance is { } id && room is not null)
                room = room with { Instances = new(room.Instances.Select(i => i.Id == id ? i with { Design = copy } : i)) };

            // The copy is another piece of furniture, so its parts get new IDs; changes of single parts and free panels
            // follow them. Sections keep theirs: they are only referred to within the design.
            var ids = d.Parts.ToDictionary(p => p.Id, _ => PartId.New());
            PartId Map(PartId id) => ids.TryGetValue(id, out var mapped) ? mapped : id;
            AxisAnchorMap anchor = a => a with { Part = a.Part is { } part ? Map(part) : null };
            var p = d.Design.Parameters;
            var parameters = p with
            {
                Interior = WithNewSeparators(p.Interior, Map),
                Overrides = new PartOverrides(p.Overrides.Select(o => KeyValuePair.Create(Map(o.Key), o.Value))),
                FreePanels = new(p.FreePanels.Select(f => f with { Id = Map(f.Id), X = anchor(f.X), Y = anchor(f.Y), Z = anchor(f.Z) })),
            };
            var parts = d.Parts.Select(part => part with { Id = Map(part.Id) }).ToList();
            return start with { Designs = [.. start.Designs, new DesignState(new Design(copy, name, parameters), parts)], Room = room };
        });
        if (error is null) Select(copy);
        return error;
    }

    private static IReadOnlyList<DesignState> Replace(State state, Design design) =>
        state.Designs.Select(d => d.Design.Id == design.Id ? d with { Design = design } : d).ToList();

    /// <summary>
    /// Makes the change: the parts of every design whose parameters changed are built again, and the whole project is
    /// checked.
    /// </summary>
    private CabinetError? Change(Func<State> change)
    {
        State next;
        try
        {
            next = change();
            if (next.Designs.Count > Design.MaxDesigns) return CabinetError.TooManyDesigns;
            var names = next.Designs.Select(d => d.Design.Name).ToList();
            if (names.Any(n => !Design.IsName(n)) || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
                return CabinetError.DesignNameInvalid;

            var designs = new List<DesignState>();
            foreach (var d in next.Designs)
            {
                var old = _state.Find(d.Design.Id);
                var unchanged = old is not null && old.Design.Parameters == d.Design.Parameters && _state.Standards == next.Standards;
                designs.Add(unchanged ? old! with { Design = d.Design } : Build(d.Design, next.Standards, old ?? d));
            }

            next = next with { Designs = designs };
            if (next.Room is { } room && RoomValidator.Validate(room, designs.Select(d => d.Design.Id).ToList()) is { } roomError)
                return roomError;
        }
        catch (CabinetCommandException e)
        {
            return e.Error;
        }

        if (Same(_state, next)) return null;

        if (_groupStart is null) Record(_state);

        // Typing back to where the group started is the same state, not an equal new one.
        MoveTo(_groupStart is not null && Same(_groupStart, next) ? _groupStart : next);
        return null;
    }

    private delegate Panels.AxisAnchor AxisAnchorMap(Panels.AxisAnchor anchor);

    /// <summary>Shelves and dividers have the IDs of their parts in the section tree.</summary>
    private static Section WithNewSeparators(Section section, Func<PartId, PartId> map) => section switch
    {
        Split split => split with
        {
            Children = new(split.Children.Select(c => c with { Section = WithNewSeparators(c.Section, map) })),
            Separators = new(split.Separators.Select(x => x with { Id = map(x.Id) })),
        },
        _ => section,
    };

    /// <summary>
    /// The space a design takes in its own coordinates: its parts, and its fittings, so that legs below the body count.
    /// </summary>
    public Box ExtentsOf(DesignId design)
    {
        var d = _state.Find(design) ?? throw new ArgumentException("No such design.", nameof(design));
        var points = d.Parts.SelectMany(p => new[] { p.Bounds.Min, p.Bounds.Max })
            .Concat(Fittings.FittingBuilder.Shapes(d.Parts, d.Design.Parameters, Standards)
                .SelectMany(f => f.Cylinders).SelectMany(c => new[] { c.From, c.To }))
            .ToList();
        return new Box(
            new Point3(points.Min(p => p.X), points.Min(p => p.Y), points.Min(p => p.Z)),
            new Point3(points.Max(p => p.X), points.Max(p => p.Y), points.Max(p => p.Z)));
    }

    /// <summary>The parts of a design, keeping the IDs of parts that still exist.</summary>
    private DesignState Build(Design design, WorkshopStandards standards, DesignState old)
    {
        var p = design.Parameters;

        // Doors and drawers disappear together with their section.
        if (p.Drawers.Any(d => SectionTree.Find(p.Interior, d.Section) is null))
            p = p with { Drawers = new(p.Drawers.Where(d => SectionTree.Find(p.Interior, d.Section) is not null)) };
        if (p.Doors.Any(d => d.Section is { } id && SectionTree.Find(p.Interior, id) is null))
            p = p with { Doors = new(p.Doors.Where(d => d.Section is not { } id || SectionTree.Find(p.Interior, id) is not null)) };
        if (CabinetValidator.Validate(p, standards) is { } error) throw new CabinetCommandException(error);

        // The current design remembers IDs within a group; another one keeps those it has.
        var known = design.Id == _current ? null : old.Parts.ToDictionary(x => x.Slot, x => x.Id);
        if (design.Id == _current && _groupStart is null) ResetKnownIds();
        var parts = CabinetBuilder.Build(p, standards, slot =>
        {
            if (known is null) return IdFor(slot);
            if (!known.TryGetValue(slot, out var id)) known[slot] = id = PartId.New();
            return id;
        });
        return new DesignState(design with { Parameters = p with { Overrides = p.Overrides.Only(parts) } }, parts);
    }

    private static bool Same(State a, State b) =>
        a.Standards == b.Standards && a.Room == b.Room && a.Designs.Count == b.Designs.Count
        && a.Designs.Zip(b.Designs).All(x => x.First.Design == x.Second.Design);

    /// <summary>The part as it would be if the user had changed nothing about it.</summary>
    public Part DefaultOf(PartId id)
    {
        var ids = Parts.ToDictionary(p => p.Slot, p => p.Id);
        return CabinetBuilder.Build(Parameters with { Overrides = PartOverrides.Empty }, Standards, slot => ids[slot])
            .First(p => p.Id == id);
    }

    /// <summary>
    /// Starts one interactive edit, such as a visit to a field. Ends a group that is already open.
    /// Every command in a group replaces the one before it and starts from the same state, so a value typed on the
    /// way, such as 1 while typing 12, cannot destroy anything. The group is one undo step.
    /// </summary>
    public void BeginGroup()
    {
        EndGroup();
        StartGroupHere();
    }

    public void EndGroup()
    {
        if (GroupHasChanges) Record(_groupStart!);
        _groupStart = null;
    }

    /// <summary>Discards the changes of the open group, which stays open. Leaves no history.</summary>
    public void RevertGroup()
    {
        if (!GroupHasChanges) return;
        _state = _groupStart!;
        StartGroupHere();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Undo() => Step(_undo, _redo);

    public bool Redo() => Step(_redo, _undo);

    /// <summary>Undo or redo shows the design that it changed.</summary>
    private bool Step(Stack<State> from, Stack<State> to)
    {
        // An open group becomes its own step, and a new group continues after the undo or redo.
        var grouping = _groupStart is not null;
        EndGroup();

        var moved = from.TryPop(out var state);
        if (moved)
        {
            to.Push(_state);
            var before = _state;
            _state = state!;
            var changed = _state.Designs.FirstOrDefault(d => before.Find(d.Design.Id)?.Design != d.Design);
            if (changed is not null) _current = changed.Design.Id;
            else if (_state.Find(_current) is null) _current = _state.Designs[0].Design.Id;
        }

        if (grouping) StartGroupHere();
        if (moved) Changed?.Invoke(this, EventArgs.Empty);
        return moved;
    }

    private void StartGroupHere()
    {
        _groupStart = _state;
        ResetKnownIds();
    }

    private void Record(State before)
    {
        _undo.Push(before);
        _redo.Clear();
    }

    private void MoveTo(State state)
    {
        _state = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private PartId IdFor(PartSlot slot)
    {
        if (!_knownIds.TryGetValue(slot, out var id))
        {
            id = PartId.New();
            _knownIds.Add(slot, id);
        }

        return id;
    }

    private void ResetKnownIds()
    {
        _knownIds.Clear();
        if (_state.Find(_current) is { } current)
            foreach (var part in current.Parts) _knownIds.Add(part.Slot, part.Id);
    }
}
