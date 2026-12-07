using System.Linq;
using System.Numerics;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Shared._CE.Chancery;
using Content.Shared._CE.Mail;
using Content.Shared.Roles;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._CE.Chancery;

/// <summary>
/// The window of the accounting desk. Its stage is read from the paper in the desk slot every frame:
/// no usable paper, a clean sheet to turn into a form, or a form to fill in.
/// Every look comes from the game stylesheet, the only colors are the warning ones of <see cref="StyleNano"/>.
/// </summary>
public sealed partial class CEAccountingDeskWindow : DefaultWindow
{
    private static readonly SpriteSpecifier CheckIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_CE/Interface/Chancery/check.png"));
    private static readonly SpriteSpecifier CrossIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_CE/Interface/Chancery/cross.png"));

    private const float TextWidth = 500;

    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    public event Action<ProtoId<CEFormPrototype>>? OnPick;
    public event Action<string, string>? OnSetField;
    public event Action? OnSend;
    public event Action? OnReset;

    private readonly CEFormSystem _form;
    private readonly SpriteSystem _sprite;
    private readonly BoxContainer _root = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6, HorizontalExpand = true, Margin = new Thickness(2) };
    private readonly ScrollContainer _scroll = new() { HScrollEnabled = false, VerticalExpand = true, HorizontalExpand = true };
    // Kept between rebuilds, so that an update from the server does not scroll the list of forms back to the top.
    private readonly ScrollContainer _formsScroll = new() { HScrollEnabled = false, VerticalExpand = true, HorizontalExpand = true };
    private readonly BoxContainer _forms = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4, VerticalAlignment = Control.VAlignment.Top };

    private Entity<CEAccountingDeskComponent> _desk;
    private List<CEMailRecipient> _residents = new();
    private Dictionary<string, List<uint>> _staff = new();
    private Dictionary<string, int> _budgets = new();
    private int _funding;
    private bool _hasGovernor;
    private string _staffKey = string.Empty;
    private Dictionary<uint, string> _jobs = new();
    private HashSet<uint> _dead = new();
    private string _residentsKey = string.Empty;
    private CECertView? _checklist;
    private BoxContainer? _checklistBox;
    private string _built = string.Empty;
    private ProtoId<CEFormCategoryPrototype>? _category;

    public CEAccountingDeskWindow()
    {
        IoCManager.InjectDependencies(this);
        _form = _entity.System<CEFormSystem>();
        _sprite = _entity.System<SpriteSystem>();

        // A fixed size: the window must not grow and shrink with the stage or with the length of a text.
        SetSize = new Vector2(580, 460);
        MinSize = new Vector2(580, 460);

        _formsScroll.AddChild(_forms);
        _scroll.AddChild(_root);
        Contents.AddChild(_scroll);
    }

    public void Setup(EntityUid owner)
    {
        _desk = (owner, _entity.GetComponent<CEAccountingDeskComponent>(owner));
        Rebuild();
    }

    public void SetState(CEAccountingDeskUiState state)
    {
        _residents = state.Residents;
        _jobs = state.Jobs;
        _dead = state.Dead;
        _checklist = state.Checklist;

        // The resident lists are filtered by job, so a change of a job redraws them too.
        var residentsKey = string.Join(';', _residents.Select(r => $"{r.RecordId}:{_jobs.GetValueOrDefault(r.RecordId)}:{_dead.Contains(r.RecordId)}"));
        var residentsChanged = residentsKey != _residentsKey;
        _residentsKey = residentsKey;
        _staff = state.Staff;
        _budgets = state.Budgets;
        _funding = state.Funding;
        _hasGovernor = state.HasGovernor;

        var staffKey = string.Join(';', _staff.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={string.Join(',', pair.Value)}:{_budgets.GetValueOrDefault(pair.Key)}")) + $"|{_funding}:{_hasGovernor}";
        var staffChanged = staffKey != _staffKey;
        _staffKey = staffKey;

        // Typing in a field must survive the answer of the server: only the checklist is redrawn.
        if (residentsChanged || staffChanged || _checklistBox == null)
            Rebuild();
        else
            BuildChecklist();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_desk.Owner == default)
            return;

        if (GetStageKey() != _built)
            Rebuild();
    }

    private string GetStageKey()
    {
        // Settings are not part of the key: typing must not rebuild the field being typed in.
        // Anything that is neither a clean sheet nor a form counts as no paper at all.
        if (_form.GetDeskPaper(_desk) is not { } paper)
            return "empty";

        if (_form.IsBlank(paper))
            return $"blank:{_category}";

        if (_entity.TryGetComponent<CEFormComponent>(paper, out var form))
        {
            // A salary list is drawn for the department chosen in the form, so the choice is part of the stage.
            var departments = string.Empty;
            if (_prototype.TryIndex(form.Form, out var proto))
            {
                foreach (var field in proto.Fields)
                {
                    if (field is CEFormFieldWorkDepartment && form.Values.TryGetValue(field.Key, out var chosen))
                        departments += $"{field.Key}={chosen};";
                }
            }

            return $"form:{paper}:{form.Form}:{_form.IsSigned(paper)}:{_residents.Count}:{departments}";
        }

        return "empty";
    }

    private void Rebuild()
    {
        _root.RemoveAllChildren();
        _checklistBox = null;
        _built = GetStageKey();
        // The stage of choosing scrolls only the list of forms, the categories stay in place.
        _scroll.VScrollEnabled = true;

        var paper = _form.GetDeskPaper(_desk);
        if (paper is { } form &&
            _entity.TryGetComponent<CEFormComponent>(form, out var formComp) &&
            _prototype.TryIndex(formComp.Form, out var proto))
        {
            BuildForm(form, formComp, proto);
        }
        else if (paper is { } blank && _form.IsBlank(blank))
        {
            BuildChoose();
        }
        else
        {
            BuildEmpty();
        }
    }

    private void BuildEmpty()
    {
        var panel = new PanelContainer { MinHeight = 140, VerticalExpand = true };
        panel.AddStyleClass(StyleClass.PanelDark);
        panel.AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            VerticalAlignment = Control.VAlignment.Center,
            HorizontalAlignment = Control.HAlignment.Center,
            Margin = new Thickness(12),
            Children = { Text(Loc.GetString("ce-accounting-desk-empty"), StyleNano.ConcerningOrangeFore) },
        });
        _root.AddChild(panel);
    }

    private void BuildChoose()
    {
        var categories = _prototype.EnumeratePrototypes<CEFormCategoryPrototype>().OrderBy(c => c.Order).ToList();
        if (_category == null || categories.All(c => c.ID != _category))
            _category = categories.FirstOrDefault()?.ID;

        _scroll.VScrollEnabled = false;
        _root.AddChild(Heading(Loc.GetString("ce-accounting-desk-choose")));

        var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8, VerticalExpand = true };
        var left = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2, MinWidth = 150 };
        _forms.RemoveAllChildren();
        _formsScroll.Orphan();

        foreach (var category in categories)
        {
            var button = NewButton();
            button.ToggleMode = true;
            button.Pressed = category.ID == _category;

            var content = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6, Margin = new Thickness(4, 1) };
            content.AddChild(new TextureRect
            {
                Texture = _sprite.Frame0(category.Icon),
                MinSize = new Vector2(28, 28),
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
                VerticalAlignment = Control.VAlignment.Center,
            });
            content.AddChild(new Label { Text = Loc.GetString(category.Name), VerticalAlignment = Control.VAlignment.Center });
            button.AddChild(content);

            var id = category.ID;
            button.OnPressed += _ =>
            {
                _category = id;
                _formsScroll.SetScrollValue(Vector2.Zero);
                Rebuild();
            };
            left.AddChild(button);
        }

        foreach (var form in _prototype.EnumeratePrototypes<CEFormPrototype>().Where(f => f.Category == _category))
        {
            var card = NewButton();
            var content = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6, Margin = new Thickness(8, 6) };
            content.AddChild(new Label { Text = Loc.GetString(form.Name), StyleClasses = { StyleClass.LabelHeading } });
            content.AddChild(new HLine());
            content.AddChild(Text(Loc.GetString(form.Description)));

            content.AddChild(new HLine());
            content.AddChild(new Label { Text = Loc.GetString("ce-accounting-desk-requires"), StyleClasses = { StyleClass.FontLarge } });
            content.AddChild(new PanelContainer
            {
                PanelOverride = new StyleBoxFlat { BackgroundColor = StyleNano.NanoGold },
                MinHeight = 2,
            });
            foreach (var requirement in form.Requirements)
            {
                content.AddChild(Text($"• {Loc.GetString(requirement)}"));
            }

            card.AddChild(content);
            var id = form.ID;
            card.OnPressed += _ => OnPick?.Invoke(id);
            _forms.AddChild(card);
        }

        row.AddChild(left);
        row.AddChild(_formsScroll);
        _root.AddChild(row);
    }

    private void BuildForm(EntityUid paper, CEFormComponent comp, CEFormPrototype proto)
    {
        var signed = _form.IsSigned(paper);

        var top = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
        var back = new Button { Text = Loc.GetString("ce-accounting-desk-back"), Disabled = !_form.CanReset(paper) };
        back.AddStyleClass(StyleClass.ButtonOpenLeft);
        back.OnPressed += _ => OnReset?.Invoke();
        top.AddChild(back);
        top.AddChild(new Label
        {
            Text = $"{Loc.GetString(_prototype.Index(proto.Category).Name)} › {Loc.GetString(proto.Name)}",
            StyleClasses = { StyleClass.LabelWeak },
            VerticalAlignment = Control.VAlignment.Center,
        });
        _root.AddChild(top);

        _root.AddChild(new Label { Text = Loc.GetString(proto.Name), StyleClasses = { StyleClass.LabelHeading } });
        _root.AddChild(Text(Loc.GetString(proto.Description)));

        foreach (var field in proto.Fields)
        {
            comp.Values.TryGetValue(field.Key, out var value);
            var key = field.Key;

            _root.AddChild(new Label { Text = Loc.GetString(field.Label), StyleClasses = { StyleClass.LabelKeyText } });
            switch (field)
            {
                case CEFormFieldResident residentField:
                {
                    var option = new OptionButton { Disabled = signed };
                    option.AddItem(Loc.GetString("ce-accounting-desk-none"), 0);
                    var selected = 0;
                    foreach (var resident in _residents)
                    {
                        // Whoever is chosen already stays in the list, the rest only if the form accepts them.
                        if (value != resident.RecordId.ToString() &&
                            !residentField.IsAllowed(_prototype,
                                _jobs.GetValueOrDefault(resident.RecordId),
                                _dead.Contains(resident.RecordId)))
                        {
                            continue;
                        }

                        option.AddItem($"{resident.Name}, {resident.JobTitle}", (int) resident.RecordId + 1);
                        if (value == resident.RecordId.ToString())
                            selected = (int) resident.RecordId + 1;
                    }

                    option.SelectId(selected);
                    option.OnItemSelected += args =>
                    {
                        args.Button.SelectId(args.Id);
                        OnSetField?.Invoke(key, args.Id == 0 ? string.Empty : (args.Id - 1).ToString());
                    };
                    _root.AddChild(option);
                    break;
                }
                case CEFormFieldJob jobField:
                {
                    var option = new OptionButton { Disabled = signed };
                    option.AddItem(Loc.GetString("ce-accounting-desk-none"), 0);
                    var jobs = _prototype.EnumeratePrototypes<JobPrototype>().Where(j => jobField.IsAllowed(_prototype, j)).OrderBy(j => Loc.GetString(j.Name)).ToList();
                    var selected = 0;
                    for (var i = 0; i < jobs.Count; i++)
                    {
                        option.AddItem(Loc.GetString(jobs[i].Name), i + 1);
                        if (value == jobs[i].ID)
                            selected = i + 1;
                    }

                    option.SelectId(selected);
                    option.OnItemSelected += args =>
                    {
                        args.Button.SelectId(args.Id);
                        OnSetField?.Invoke(key, args.Id == 0 ? string.Empty : jobs[args.Id - 1].ID);
                    };
                    _root.AddChild(option);
                    break;
                }
                case CEFormFieldWorkDepartment:
                {
                    var option = new OptionButton { Disabled = signed };
                    option.AddItem(Loc.GetString("ce-accounting-desk-none"), 0);
                    var departments = _prototype.EnumeratePrototypes<CEWorkDepartmentPrototype>()
                        .OrderBy(d => Loc.GetString(_prototype.Index(d.Department).Name))
                        .ToList();
                    var selected = 0;
                    for (var i = 0; i < departments.Count; i++)
                    {
                        option.AddItem(Loc.GetString(_prototype.Index(departments[i].Department).Name), i + 1);
                        if (value == departments[i].ID)
                            selected = i + 1;
                    }

                    option.SelectId(selected);
                    option.OnItemSelected += args =>
                    {
                        args.Button.SelectId(args.Id);
                        OnSetField?.Invoke(key, args.Id == 0 ? string.Empty : departments[args.Id - 1].ID);
                    };
                    _root.AddChild(option);
                    break;
                }
                case CEFormFieldSalaries salariesField:
                {
                    comp.Values.TryGetValue(salariesField.DepartmentField, out var department);
                    _root.AddChild(BuildSalaries(key, department, value ?? string.Empty, signed));
                    break;
                }
                case CEFormFieldFunding:
                {
                    _root.AddChild(BuildFunding(key, value ?? string.Empty, signed));
                    break;
                }
                default:
                {
                    var edit = new LineEdit { Text = value ?? string.Empty, Editable = !signed };
                    edit.OnTextEntered += args => OnSetField?.Invoke(key, args.Text);
                    edit.OnFocusExit += args => OnSetField?.Invoke(key, args.Text);
                    _root.AddChild(edit);
                    break;
                }
            }
        }

        if (signed)
            _root.AddChild(Text($"[bold]{Loc.GetString("ce-accounting-desk-signed")}[/bold]", StyleNano.ConcerningOrangeFore));

        _root.AddChild(new HLine { Margin = new Thickness(0, 4) });

        _checklistBox = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
        _root.AddChild(_checklistBox);
        BuildChecklist();
    }

    private static readonly (string State, int Value)[] Coins = [("p", 1000), ("g", 100), ("s", 10), ("c", 1)];

    /// <summary>
    /// A name and a sum of coins for every person of the chosen department, with the coins drawn as they will be paid
    /// and what is left of the funding. A sum is sent to the server when the field is left.
    /// </summary>
    private Control BuildSalaries(string key, string? department, string value, bool signed)
    {
        var panel = new PanelContainer();
        panel.AddStyleClass(StyleClass.PanelDark);
        var list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 5, Margin = new Thickness(8) };
        panel.AddChild(list);

        if (string.IsNullOrEmpty(department) || !_staff.TryGetValue(department, out var staff))
        {
            list.AddChild(Text(Loc.GetString("ce-salary-widget-pick"), StyleNano.ConcerningOrangeFore));
            return panel;
        }

        if (staff.Count == 0)
        {
            list.AddChild(Text(Loc.GetString("ce-salary-widget-empty"), StyleNano.ConcerningOrangeFore));
            return panel;
        }

        CEFormFieldSalaries.TryParse(value, out var sums);
        var budget = _budgets.GetValueOrDefault(department);

        var budgetBox = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        var leftBox = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        list.AddChild(budgetBox);
        list.AddChild(leftBox);
        list.AddChild(new HLine());

        void Summarize()
        {
            var assigned = 0;
            foreach (var id in staff)
            {
                assigned += sums.GetValueOrDefault(id);
            }

            budgetBox.RemoveAllChildren();
            budgetBox.AddChild(new Label { Text = Loc.GetString("ce-salary-widget-budget", ("budget", string.Empty)), VerticalAlignment = Control.VAlignment.Center });
            AddCoins(budgetBox, budget);

            leftBox.RemoveAllChildren();
            var over = assigned > budget;
            leftBox.AddChild(new Label
            {
                Text = over
                    ? Loc.GetString("ce-salary-widget-over", ("over", string.Empty))
                    : Loc.GetString("ce-salary-widget-left", ("left", string.Empty)),
                FontColorOverride = over ? StyleNano.DangerousRedFore : null,
                VerticalAlignment = Control.VAlignment.Center,
            });
            AddCoins(leftBox, Math.Abs(budget - assigned));
        }

        foreach (var id in staff)
        {
            var resident = _residents.FirstOrDefault(r => r.RecordId == id);
            var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
            row.AddChild(new Label
            {
                Text = $"{resident.Name}, {resident.JobTitle}",
                HorizontalExpand = true,
                ClipText = true,
                VerticalAlignment = Control.VAlignment.Center,
            });

            var coins = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 4, MinWidth = 120 };
            var edit = new LineEdit
            {
                Text = sums.GetValueOrDefault(id).ToString(),
                Editable = !signed,
                MinWidth = 70,
            };

            var recordId = id;
            edit.OnTextChanged += args =>
            {
                var parsed = int.TryParse(args.Text, out var sum) ? Math.Clamp(sum, 0, CEFormFieldSum.MaxSum) : 0;
                sums[recordId] = parsed;
                coins.RemoveAllChildren();
                AddCoins(coins, parsed);
                Summarize();
            };

            // The server gets the whole list once the person stops typing.
            void Send()
            {
                OnSetField?.Invoke(key, CEFormFieldSalaries.Serialize(staff.Select(s => new KeyValuePair<uint, int>(s, sums.GetValueOrDefault(s)))));
            }

            edit.OnTextEntered += _ => Send();
            edit.OnFocusExit += _ => Send();

            AddCoins(coins, sums.GetValueOrDefault(id));
            row.AddChild(edit);
            row.AddChild(coins);
            list.AddChild(row);
        }

        Summarize();
        return panel;
    }

    /// <summary>
    /// A sum of coins for every working department and for the governor, if there is one, with the whole funding
    /// of the city and what is left of it. Whatever is left goes to the departments equally.
    /// </summary>
    private Control BuildFunding(string key, string value, bool signed)
    {
        var panel = new PanelContainer();
        panel.AddStyleClass(StyleClass.PanelDark);
        var list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 5, Margin = new Thickness(8) };
        panel.AddChild(list);

        CEFormFieldFunding.TryParse(value, out var sums);

        var lines = new List<(string Id, string Name)>();
        foreach (var work in _prototype.EnumeratePrototypes<CEWorkDepartmentPrototype>()
                     .OrderBy(d => Loc.GetString(_prototype.Index(d.Department).Name)))
        {
            lines.Add((work.ID, Loc.GetString(_prototype.Index(work.Department).Name)));
        }

        if (_hasGovernor)
            lines.Add((CEFormFieldFunding.GovernorLine, Loc.GetString("ce-form-funding-governor")));

        var totalBox = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        var leftBox = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        list.AddChild(totalBox);
        list.AddChild(leftBox);
        list.AddChild(new HLine());

        void Summarize()
        {
            var assigned = 0;
            foreach (var (id, _) in lines)
            {
                assigned += sums.GetValueOrDefault(id);
            }

            totalBox.RemoveAllChildren();
            totalBox.AddChild(new Label { Text = Loc.GetString("ce-funding-widget-total", ("total", string.Empty)), VerticalAlignment = Control.VAlignment.Center });
            AddCoins(totalBox, _funding);

            leftBox.RemoveAllChildren();
            var over = assigned > _funding;
            leftBox.AddChild(new Label
            {
                Text = over
                    ? Loc.GetString("ce-salary-widget-over", ("over", string.Empty))
                    : Loc.GetString("ce-funding-widget-left", ("left", string.Empty)),
                FontColorOverride = over ? StyleNano.DangerousRedFore : null,
                VerticalAlignment = Control.VAlignment.Center,
            });
            AddCoins(leftBox, Math.Abs(_funding - assigned));
        }

        foreach (var (id, name) in lines)
        {
            var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
            row.AddChild(new Label
            {
                Text = name,
                HorizontalExpand = true,
                ClipText = true,
                VerticalAlignment = Control.VAlignment.Center,
            });

            var coins = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 4, MinWidth = 120 };
            var edit = new LineEdit
            {
                Text = sums.GetValueOrDefault(id).ToString(),
                Editable = !signed,
                MinWidth = 70,
            };

            var line = id;
            edit.OnTextChanged += args =>
            {
                var parsed = int.TryParse(args.Text, out var sum) ? Math.Clamp(sum, 0, CEFormFieldSum.MaxSum) : 0;
                sums[line] = parsed;
                coins.RemoveAllChildren();
                AddCoins(coins, parsed);
                Summarize();
            };

            // The server gets the whole list once the person stops typing.
            void Send()
            {
                OnSetField?.Invoke(key, CEFormFieldFunding.Serialize(lines.Select(l => new KeyValuePair<string, int>(l.Id, sums.GetValueOrDefault(l.Id)))));
            }

            edit.OnTextEntered += _ => Send();
            edit.OnFocusExit += _ => Send();

            AddCoins(coins, sums.GetValueOrDefault(id));
            row.AddChild(edit);
            row.AddChild(coins);
            list.AddChild(row);
        }

        Summarize();
        return panel;
    }

    /// <summary>
    /// A sum as the coins it is paid in: an icon and a count for every denomination.
    /// </summary>
    private void AddCoins(BoxContainer box, int sum)
    {
        if (sum <= 0)
        {
            box.AddChild(new Label { Text = "0", VerticalAlignment = Control.VAlignment.Center });
            return;
        }

        foreach (var (state, value) in Coins)
        {
            var count = sum / value;
            sum %= value;
            if (count <= 0)
                continue;

            box.AddChild(new TextureRect
            {
                Texture = _sprite.Frame0(new SpriteSpecifier.Rsi(new ResPath("/Textures/_CE/Interface/coins.rsi"), state)),
                MinSize = new Vector2(20, 20),
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
                VerticalAlignment = Control.VAlignment.Center,
            });
            box.AddChild(new Label { Text = count.ToString(), VerticalAlignment = Control.VAlignment.Center });
        }
    }

    /// <summary>
    /// What the form needs signed, how far the paper is from it, and the button to send it.
    /// The tree of the certification is laid out as the ways to pass it: what every way needs, then one card per way.
    /// </summary>
    private void BuildChecklist()
    {
        if (_checklistBox == null)
            return;

        _checklistBox.RemoveAllChildren();

        var list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 5, Margin = new Thickness(8) };
        var certified = _checklist?.Passed ?? false;

        if (_checklist != null)
        {
            var ways = GetWays(_checklist);
            var common = ways[0].Atoms.Where(atom => ways.All(way => way.Atoms.Contains(atom))).ToList();
            var rest = ways
                .Select(way => (Way: way, Atoms: way.Atoms.Where(atom => !common.Contains(atom)).ToList(), Cost: GetCost(way.Atoms)))
                .OrderBy(way => way.Cost)
                .ToList();
            var several = rest.Count(way => way.Atoms.Count > 0) > 1;
            var best = rest[0].Cost;

            if (certified)
                list.AddChild(Text($"[bold]{Loc.GetString("ce-cert-done")}[/bold]", StyleNano.GoodGreenFore));
            else if (best >= Impossible)
                list.AddChild(Text($"[bold]{Loc.GetString("ce-cert-impossible")}[/bold]", StyleNano.DangerousRedFore));
            else
                list.AddChild(Text($"[bold]{Loc.GetString("ce-cert-missing", ("count", best))}[/bold]"));

            if (common.Count > 0)
            {
                list.AddChild(new Label { Text = Loc.GetString(several ? "ce-cert-required" : "ce-cert-needed"), StyleClasses = { StyleClass.LabelKeyText } });
                foreach (var atom in common)
                {
                    list.AddChild(BuildAtom(atom));
                }
            }

            if (several)
            {
                list.AddChild(new Label { Text = Loc.GetString("ce-cert-one-of"), StyleClasses = { StyleClass.LabelKeyText } });
                var number = 0;
                foreach (var (way, atoms, cost) in rest)
                {
                    number++;
                    list.AddChild(BuildWay(way, atoms, cost, number, !certified && cost == best && cost < Impossible));
                }
            }
        }

        var panel = new PanelContainer();
        panel.AddStyleClass(StyleClass.PanelDark);
        panel.AddChild(list);
        _checklistBox.AddChild(panel);

        if (!certified)
            _checklistBox.AddChild(Text(Loc.GetString("ce-accounting-desk-cert-hint"), StyleNano.ConcerningOrangeFore));

        // Green only when the request can pass, otherwise the plain button: sending is still allowed.
        var send = new Button { Text = Loc.GetString("ce-accounting-desk-send"), Margin = new Thickness(0, 4, 0, 0) };
        send.AddStyleClass(StyleClass.ButtonOpenLeft);
        if (certified)
            send.AddStyleClass(StyleClass.Positive);
        send.OnPressed += _ => OnSend?.Invoke();
        _checklistBox.AddChild(send);
    }

    /// <summary>
    /// Signatures that no way can collect, larger than any real count.
    /// </summary>
    private const int Impossible = 1_000_000;

    /// <summary>
    /// One way to pass the certification: the names of the choices made on the way and what it needs.
    /// </summary>
    private sealed record CertWay(List<string> Titles, List<CECertView> Atoms);

    private static List<CertWay> GetWays(CECertView view)
    {
        List<CertWay> result;
        switch (view.Kind)
        {
            case CECertViewKind.All:
                result = new List<CertWay> { new(new List<string>(), new List<CECertView>()) };
                foreach (var child in view.Children)
                {
                    var childWays = GetWays(child);
                    result = result
                        .SelectMany(a => childWays.Select(b => new CertWay(a.Titles.Concat(b.Titles).ToList(), a.Atoms.Concat(b.Atoms).ToList())))
                        .ToList();
                }

                break;
            case CECertViewKind.Any:
                result = view.Children.SelectMany(GetWays).ToList();
                break;
            default:
                var titles = new List<string>();
                if (view.Title is { } own)
                    titles.Add(own);

                return new List<CertWay> { new(titles, new List<CECertView> { view }) };
        }

        if (view.Title is { } title)
            result = result.Select(way => way with { Titles = way.Titles.Prepend(title).ToList() }).ToList();

        return result;
    }

    private static int GetCost(IEnumerable<CECertView> atoms)
    {
        var total = 0;
        foreach (var atom in atoms)
        {
            total = Math.Min(Impossible, total + GetCost(atom));
        }

        return total;
    }

    /// <summary>
    /// How many more signatures the node needs at least.
    /// </summary>
    private static int GetCost(CECertView view)
    {
        if (view.Passed)
            return 0;

        switch (view.Kind)
        {
            case CECertViewKind.Signer:
                return view.People.Count > 0 ? 1 : Impossible;
            case CECertViewKind.Threshold:
                return Math.Max(0, view.Need - view.Have);
            case CECertViewKind.Council:
            {
                var costs = view.Children.Where(child => !child.Passed).Select(child => GetCost(child)).OrderBy(cost => cost).ToList();
                var missing = view.Need - view.Have;
                return missing > costs.Count ? Impossible : Sum(costs.Take(missing));
            }
            case CECertViewKind.All:
                return GetCost(view.Children);
            case CECertViewKind.Any:
                return view.Children.Count > 0 ? view.Children.Min(child => GetCost(child)) : Impossible;
            default:
                return Impossible;
        }
    }

    private static int Sum(IEnumerable<int> costs)
    {
        var total = 0;
        foreach (var cost in costs)
        {
            total = Math.Min(Impossible, total + cost);
        }

        return total;
    }

    /// <summary>
    /// A card of one way: its name, how far it is, and what it needs. A way that cannot pass shows only why.
    /// </summary>
    private Control BuildWay(CertWay way, List<CECertView> atoms, int cost, int number, bool best)
    {
        var dead = cost >= Impossible;
        var done = cost == 0;

        var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4, Margin = new Thickness(8, 6) };
        var header = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
        header.AddChild(new Label
        {
            Text = way.Titles.Count > 0 ? string.Join(" · ", way.Titles) : Loc.GetString("ce-cert-way", ("number", number)),
            StyleClasses = { StyleClass.LabelKeyText },
            HorizontalExpand = true,
            ClipText = true,
        });
        header.AddChild(new Label
        {
            Text = done
                ? Loc.GetString("ce-cert-way-done")
                : dead
                    ? Loc.GetString("ce-cert-way-dead")
                    : Loc.GetString("ce-cert-way-left", ("count", cost)),
            FontColorOverride = done ? StyleNano.GoodGreenFore : dead ? StyleNano.DisabledFore : StyleNano.ConcerningOrangeFore,
        });
        box.AddChild(header);

        foreach (var atom in atoms)
        {
            // A way that cannot pass is explained by its failed conditions, the passed ones are noise.
            if (atom.Kind == CECertViewKind.Condition && atom.Passed)
                continue;

            if (dead && GetCost(atom) < Impossible)
                continue;

            box.AddChild(BuildAtom(atom));
        }

        var card = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = StyleNano.FancyTreeEvenRowColor,
                BorderColor = done ? StyleNano.GoodGreenFore : best ? StyleNano.NanoGold : StyleNano.ButtonColorDefault,
                BorderThickness = new Thickness(1),
            },
            Modulate = dead ? Color.White.WithAlpha(0.5f) : Color.White,
        };
        card.AddChild(box);
        return card;
    }

    /// <summary>
    /// One requirement: a condition, a signature, a share of a group or the votes of the departments.
    /// </summary>
    private Control BuildAtom(CECertView atom)
    {
        var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 3 };

        switch (atom.Kind)
        {
            case CECertViewKind.Signer:
                box.AddChild(Row(atom.Passed, $"{Loc.GetString("ce-cert-signer", ("text", Capitalize(atom.Text)))} {People(atom.People)}"));
                break;
            case CECertViewKind.Threshold:
                box.AddChild(Row(atom.Passed, Loc.GetString("ce-cert-progress", ("text", Capitalize(atom.Text)), ("have", atom.Have), ("need", atom.Need))));
                box.AddChild(Bar(atom.Have, atom.Need));
                box.AddChild(Text(People(atom.People)));
                break;
            case CECertViewKind.Council:
                box.AddChild(Row(atom.Passed, Loc.GetString("ce-cert-progress", ("text", Capitalize(atom.Text)), ("have", atom.Have), ("need", atom.Need))));
                box.AddChild(Bar(atom.Have, atom.Need));
                foreach (var vote in atom.Children)
                {
                    var text = vote.Kind == CECertViewKind.Condition
                        ? Capitalize(vote.Text)
                        : vote.Kind == CECertViewKind.Threshold
                            ? $"{Loc.GetString("ce-cert-progress", ("text", vote.Department is { } department ? FormattedMessage.EscapeText(department) : Capitalize(vote.Text)), ("have", vote.Have), ("need", vote.Need))} {People(vote.People)}"
                            : $"{Loc.GetString("ce-cert-signer", ("text", vote.Department is { } name ? FormattedMessage.EscapeText(name) : Capitalize(vote.Text)))} {People(vote.People)}";
                    var row = Row(vote.Passed, text);
                    row.Margin = new Thickness(20, 0, 0, 0);
                    box.AddChild(row);
                }

                break;
            default:
                box.AddChild(Row(atom.Passed, Capitalize(atom.Text)));
                break;
        }

        return box;
    }

    private BoxContainer Row(bool passed, string markup)
    {
        var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
        row.AddChild(new TextureRect
        {
            Texture = _sprite.Frame0(passed ? CheckIcon : CrossIcon),
            MinSize = new Vector2(16, 16),
            Stretch = TextureRect.StretchMode.Scale,
            VerticalAlignment = Control.VAlignment.Top,
        });
        row.AddChild(Text(markup));
        return row;
    }

    /// <summary>
    /// Names in one wrapping line, those who signed in green.
    /// </summary>
    private static string People(List<CECertPerson> people)
    {
        return string.Join(" · ", people.Select(person => person.Signed
            ? $"[bold][color={StyleNano.GoodGreenFore.ToHex()}]{FormattedMessage.EscapeText(person.Name)}[/color][/bold]"
            : FormattedMessage.EscapeText(person.Name)));
    }

    private static ProgressBar Bar(int have, int need)
    {
        return new ProgressBar
        {
            MinValue = 0,
            MaxValue = Math.Max(1, need),
            Value = Math.Min(have, need),
            MinHeight = 6,
            ForegroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = have >= need ? StyleNano.GoodGreenFore : StyleNano.NanoGold },
            BackgroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = StyleNano.ButtonColorDefault },
        };
    }

    /// <summary>
    /// A text of the server as the start of a line, safe for markup.
    /// </summary>
    private static string Capitalize(string text)
    {
        return FormattedMessage.EscapeText(text.Length == 0 ? text : text.Substring(0, 1).ToUpper() + text.Substring(1));
    }

    private static ContainerButton NewButton()
    {
        var button = new ContainerButton { HorizontalExpand = true };
        button.AddStyleClass(ContainerButton.StyleClassButton);
        button.AddStyleClass(StyleClass.ButtonOpenLeft);
        return button;
    }

    private static Label Heading(string text)
    {
        return new Label { Text = text, StyleClasses = { StyleClass.LabelHeading } };
    }

    private static RichTextLabel Text(string markup, Color? color = null)
    {
        // Capped and expanding, otherwise a long line widens the whole window.
        var label = new RichTextLabel { HorizontalExpand = true, MaxWidth = TextWidth };
        label.SetMessage(FormattedMessage.FromMarkupPermissive(markup), null, color);
        return label;
    }
}
