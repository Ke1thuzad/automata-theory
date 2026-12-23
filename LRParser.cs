using System;
using System.Collections.Generic;
using System.Linq;

namespace RaGsystems;

public sealed record GrammarOccur(string Symbol, int RuleId, int Position) {
    public static readonly GrammarOccur Bottom = new(LRParser.Bottom, 0, 0);

    public override string ToString() =>
        Symbol == LRParser.Bottom ? "⊥00" : $"{Symbol}{RuleId}{Position}";
}

public enum LRActionKind {
    Error,
    Shift,
    Reduce,
    Accept
}

public sealed record LRAction(LRActionKind Kind, int RuleNumber = 0) {
    public static readonly LRAction ErrorAction = new(LRActionKind.Error);
    public static readonly LRAction ShiftAction = new(LRActionKind.Shift);
    public static readonly LRAction AcceptAction = new(LRActionKind.Accept);

    public string ShortText => Kind switch {
        LRActionKind.Shift => "П",
        LRActionKind.Reduce => $"С{RuleNumber}",
        LRActionKind.Accept => "Д",
        _ => ""
    };

    public string FullText => Kind switch {
        LRActionKind.Shift => "ПЕРЕНОС",
        LRActionKind.Reduce => $"СВЕРТКА {RuleNumber}",
        LRActionKind.Accept => "ДОПУСК",
        _ => "ОШИБКА"
    };
}

public sealed record LRStep(string Configuration, string ActionText, string TransitionText);

public sealed class LRParser {
    public const string Bottom = "⊥";
    public const string AugmentedLhs = "S'";

    public bool UseSingleIndex { get; private set; }
    public string BottomStateName => FormatOccur(GrammarOccur.Bottom);

    public CFGrammar Grammar { get; }
    public List<(int Id, ProductionRule Rule)> AugmentedRules { get; } = new();
    public List<GrammarOccur> Occurrences { get; } = new();
    public Dictionary<GrammarOccur, List<GrammarOccur>> OFirst { get; } = new();
    public Dictionary<GrammarOccur, List<GrammarOccur>> Oblow { get; } = new();
    public HashSet<GrammarOccur> NonDeterministic { get; } = new();
    public Dictionary<string, List<GrammarOccur>> StateMap { get; } = new();
    public List<string> States { get; } = new();
    public Dictionary<(string State, string Symbol), string> GTable { get; } = new();
    public Dictionary<(string State, string Terminal), LRAction> FTable { get; } = new();
    public Dictionary<string, HashSet<string>> Follow { get; } = new();
    public List<string> Conflicts { get; } = new();

    private readonly List<string> _terminals;
    private readonly List<string> _nonTerminals;
    private readonly List<string> _vocab;

    public LRParser(CFGrammar grammar) {
        Grammar = grammar ?? throw new ArgumentNullException(nameof(grammar));

        foreach (ProductionRule r in grammar.Rules) {
            if (r.RHS.Count == 0 || (r.RHS.Count == 1 && (r.RHS[0] == "ε" || r.RHS[0] == "")))
                throw new InvalidOperationException($"LR(OBLOW)-анализатор не поддерживает ε-правила: {r}");
        }

        _terminals = grammar.Terminals.ToList();
        _nonTerminals = OrderNonTerminals(grammar);
        _vocab = new List<string>(_terminals);
        _vocab.AddRange(_nonTerminals);

        BuildAugmentedRules();
        BuildOFirst();
        BuildOblow();
        BuildTransitionTable();
        ComputeFollow();
        BuildActionTable();
    }

    private static List<string> OrderNonTerminals(CFGrammar grammar) {
        List<string> ordered = new() { grammar.StartSymbol };
        foreach (ProductionRule rule in grammar.Rules) {
            if (!ordered.Contains(rule.LHS))
                ordered.Add(rule.LHS);
        }
        foreach (string nt in grammar.NonTerminals) {
            if (!ordered.Contains(nt))
                ordered.Add(nt);
        }
        return ordered;
    }

    private void BuildAugmentedRules() {
        string augLhs = AugmentedLhs;
        while (Grammar.NonTerminals.Contains(augLhs))
            augLhs += "'";

        AugmentedRules.Add((0, new ProductionRule(augLhs, new List<string> { Grammar.StartSymbol })));
        for (int i = 0; i < Grammar.Rules.Count; i++)
            AugmentedRules.Add((i + 1, Grammar.Rules[i]));

        UseSingleIndex = AugmentedRules.All(r => r.Rule.RHS.Count == r.Rule.RHS.Distinct().Count());

        Occurrences.Add(GrammarOccur.Bottom);
        foreach ((int id, ProductionRule rule) in AugmentedRules) {
            for (int j = 0; j < rule.RHS.Count; j++)
                Occurrences.Add(new GrammarOccur(rule.RHS[j], id, j + 1));
        }
    }

    public string FormatOccur(GrammarOccur occ) =>
        occ.Symbol == Bottom
            ? (UseSingleIndex ? Bottom : "⊥00")
            : (UseSingleIndex ? $"{occ.Symbol}{occ.RuleId}" : $"{occ.Symbol}{occ.RuleId}{occ.Position}");

    private List<GrammarOccur> ComputeOFirst(GrammarOccur occ, HashSet<GrammarOccur> visited) {
        List<GrammarOccur> result = new() { occ };
        foreach ((int id, ProductionRule rule) in AugmentedRules) {
            if (rule.LHS != occ.Symbol)
                continue;

            GrammarOccur firstOcc = new(rule.RHS[0], id, 1);
            if (!visited.Add(firstOcc))
                continue;

            if (rule.RHS[0] == occ.Symbol)
                result.Add(firstOcc);
            else
                result.AddRange(ComputeOFirst(firstOcc, visited));
        }
        return result.Distinct().ToList();
    }

    private void BuildOFirst() {
        foreach (GrammarOccur occ in Occurrences) {
            if (occ == GrammarOccur.Bottom)
                continue;
            OFirst[occ] = ComputeOFirst(occ, new HashSet<GrammarOccur> { occ });
        }
    }

    private void BuildOblow() {
        foreach (GrammarOccur occ in Occurrences)
            Oblow[occ] = new List<GrammarOccur>();

        foreach ((int id, ProductionRule rule) in AugmentedRules) {
            if (id == 0) {
                GrammarOccur s0 = new(rule.RHS[0], 0, 1);
                foreach (GrammarOccur target in OFirst[s0]) {
                    if (!Oblow[GrammarOccur.Bottom].Contains(target))
                        Oblow[GrammarOccur.Bottom].Add(target);
                }
            } else {
                for (int j = 0; j < rule.RHS.Count - 1; j++) {
                    GrammarOccur cur = new(rule.RHS[j], id, j + 1);
                    GrammarOccur nxt = new(rule.RHS[j + 1], id, j + 2);
                    foreach (GrammarOccur target in OFirst[nxt]) {
                        if (!Oblow[cur].Contains(target))
                            Oblow[cur].Add(target);
                    }
                }
            }
        }
    }

    private string FormatStateName(IReadOnlyList<GrammarOccur> occurs) {
        if (occurs.Count == 1)
            return FormatOccur(occurs[0]);
        return "{" + string.Join("; ", occurs.Select(FormatOccur)) + "}";
    }

    private string RegisterState(List<GrammarOccur> occurs) {
        string name = FormatStateName(occurs);
        if (!StateMap.ContainsKey(name)) {
            StateMap[name] = occurs;
            States.Add(name);
        }
        return name;
    }

    private void BuildTransitionTable() {
        Dictionary<(GrammarOccur Source, string Symbol), List<GrammarOccur>> raw = new();
        foreach (GrammarOccur x in Occurrences) {
            foreach (GrammarOccur y in Oblow[x]) {
                (GrammarOccur x, string Symbol) key = (x, y.Symbol);
                if (!raw.TryGetValue(key, out List<GrammarOccur> list)) {
                    list = new List<GrammarOccur>();
                    raw[key] = list;
                }
                if (!list.Contains(y))
                    list.Add(y);
            }
        }

        foreach (List<GrammarOccur> list in raw.Values) {
            if (list.Count > 1) {
                foreach (GrammarOccur occ in list)
                    NonDeterministic.Add(occ);
            }
        }

        string init = RegisterState(new List<GrammarOccur> { GrammarOccur.Bottom });
        Queue<string> queue = new();
        queue.Enqueue(init);

        while (queue.Count > 0) {
            string state = queue.Dequeue();
            List<GrammarOccur> members = StateMap[state];

            foreach (string sym in _vocab) {
                List<GrammarOccur> targets = new();
                foreach (GrammarOccur occ in members) {
                    if (raw.TryGetValue((occ, sym), out List<GrammarOccur> found)) {
                        foreach (GrammarOccur t in found) {
                            if (!targets.Contains(t))
                                targets.Add(t);
                        }
                    }
                }

                if (targets.Count > 0) {
                    bool isNew = !StateMap.ContainsKey(FormatStateName(targets));
                    string targetState = RegisterState(targets);
                    GTable[(state, sym)] = targetState;
                    if (isNew)
                        queue.Enqueue(targetState);
                }
            }
        }
    }

    private void ComputeFollow() {
        foreach (string nt in _nonTerminals)
            Follow[nt] = new HashSet<string>();

        Follow[Grammar.StartSymbol].Add(Bottom);

        bool changed = true;
        while (changed) {
            changed = false;
            foreach (ProductionRule rule in Grammar.Rules) {
                for (int i = 0; i < rule.RHS.Count; i++) {
                    string sym = rule.RHS[i];
                    if (!Grammar.NonTerminals.Contains(sym))
                        continue;

                    if (i == rule.RHS.Count - 1) {
                        foreach (string t in Follow[rule.LHS]) {
                            if (Follow[sym].Add(t))
                                changed = true;
                        }
                    } else {
                        string nxt = rule.RHS[i + 1];
                        if (Grammar.Terminals.Contains(nxt)) {
                            if (Follow[sym].Add(nxt))
                                changed = true;
                        } else {
                            GrammarOccur dummy = new(nxt, 0, 1);
                            foreach (GrammarOccur f in ComputeOFirst(dummy, new HashSet<GrammarOccur> { dummy })) {
                                if (Grammar.Terminals.Contains(f.Symbol) && Follow[sym].Add(f.Symbol))
                                    changed = true;
                            }
                        }
                    }
                }
            }
        }
    }

    private void SetAction(string state, string term, LRAction action) {
        (string state, string term) key = (state, term);
        if (FTable.TryGetValue(key, out LRAction existing)) {
            Conflicts.Add($"Конфликт в f({state}, {term}): {existing.FullText} и {action.FullText}");
            return;
        }
        FTable[key] = action;
    }

    private void BuildActionTable() {
        List<string> cols = new(_terminals) { Bottom };

        foreach (string state in States) {
            List<GrammarOccur> members = StateMap[state];
            foreach (string t in cols) {
                if (members.Count == 1 && members[0].RuleId == 0 && members[0].Position == 1 && t == Bottom) {
                    SetAction(state, t, LRAction.AcceptAction);
                    continue;
                }

                if (t != Bottom && GTable.ContainsKey((state, t)))
                    SetAction(state, t, LRAction.ShiftAction);

                foreach (GrammarOccur occ in members) {
                    if (occ.RuleId == 0)
                        continue;
                    ProductionRule rule = AugmentedRules[occ.RuleId].Rule;
                    if (occ.Position == rule.RHS.Count && Follow[rule.LHS].Contains(t))
                        SetAction(state, t, new LRAction(LRActionKind.Reduce, occ.RuleId));
                }
            }
        }
    }

    public LRAction GetAction(string state, string term) =>
        FTable.TryGetValue((state, term), out LRAction act) ? act : LRAction.ErrorAction;

    public bool TryTokenize(string input, out List<string> tokens, out string error) {
        tokens = new List<string>();
        error = null;
        if (string.IsNullOrEmpty(input))
            return true;

        List<string> sortedTerms = _terminals.OrderByDescending(t => t.Length).ToList();
        int idx = 0;
        while (idx < input.Length) {
            string matched = sortedTerms.FirstOrDefault(t =>
                t.Length > 0 && idx + t.Length <= input.Length &&
                string.CompareOrdinal(input, idx, t, 0, t.Length) == 0);

            if (matched == null) {
                error = $"Неизвестный символ '{input[idx]}' в позиции {idx + 1}.";
                return false;
            }

            tokens.Add(matched);
            idx += matched.Length;
        }
        return true;
    }

    public bool Parse(string input, out List<LRStep> steps, out List<int> reduceRules, out string error) {
        steps = new List<LRStep>();
        reduceRules = new List<int>();
        error = null;

        if (!TryTokenize(input, out List<string> tokens, out error))
            return false;

        List<string> stack = new() { BottomStateName };
        int pos = 0;
        const int maxSteps = 1000;

        for (int iter = 0; iter < maxSteps; iter++) {
            string stackStr = string.Join("", stack);
            string remInput = (pos < tokens.Count ? string.Join("", tokens.Skip(pos)) : "") + Bottom;
            string outStr = reduceRules.Count == 0 ? "ε" : string.Join("", reduceRules);
            string config = $"({stackStr}, {remInput}, {outStr})";

            string top = stack[^1];
            string lookahead = pos < tokens.Count ? tokens[pos] : Bottom;
            LRAction action = GetAction(top, lookahead);

            switch (action.Kind) {
                case LRActionKind.Accept:
                    steps.Add(new LRStep(config, $"f({top}, {lookahead}) = ДОПУСК", "-"));
                    return true;

                case LRActionKind.Shift:
                    if (!GTable.TryGetValue((top, lookahead), out string nextState)) {
                        error = $"Не найден переход g({top}, {lookahead}).";
                        steps.Add(new LRStep(config, $"f({top}, {lookahead}) = ОШИБКА", "-"));
                        return false;
                    }
                    steps.Add(new LRStep(config, $"f({top}, {lookahead}) = ПЕРЕНОС", $"g({top}, {lookahead}) = {nextState}"));
                    stack.Add(nextState);
                    pos++;
                    break;

                case LRActionKind.Reduce:
                    ProductionRule rule = AugmentedRules[action.RuleNumber].Rule;
                    for (int k = 0; k < rule.RHS.Count; k++)
                        stack.RemoveAt(stack.Count - 1);

                    string uncovered = stack[^1];
                    if (!GTable.TryGetValue((uncovered, rule.LHS), out string gotoState)) {
                        error = $"Не найден переход g({uncovered}, {rule.LHS}) после свертки p{action.RuleNumber}.";
                        steps.Add(new LRStep(config, $"f({top}, {lookahead}) = СВЕРТКА {action.RuleNumber}", "ОШИБКА"));
                        return false;
                    }
                    steps.Add(new LRStep(config, $"f({top}, {lookahead}) = СВЕРТКА {action.RuleNumber}", $"g({uncovered}, {rule.LHS}) = {gotoState}"));
                    stack.Add(gotoState);
                    reduceRules.Add(action.RuleNumber);
                    break;

                default:
                    steps.Add(new LRStep(config, $"f({top}, {lookahead}) = ОШИБКА", "-"));
                    error = $"Ошибка разбора в состоянии {top} при входном символе {lookahead}.";
                    return false;
            }
        }

        error = "Превышен лимит шагов разбора.";
        return false;
    }

    public List<string> BuildRightmostDerivation(List<int> reduceRules) {
        List<int> forward = new(reduceRules);
        forward.Reverse();

        List<string> current = new() { Grammar.StartSymbol };
        List<string> derivation = new() { string.Join("", current) };

        foreach (int num in forward) {
            ProductionRule rule = AugmentedRules[num].Rule;
            int ntIndex = current.FindLastIndex(s => s == rule.LHS);
            if (ntIndex < 0)
                break;

            current.RemoveAt(ntIndex);
            current.InsertRange(ntIndex, rule.RHS);
            derivation.Add(string.Join("", current));
        }

        return derivation;
    }

    public void PrintOblowMatrix() {
        List<GrammarOccur> cols = Occurrences.Where(o => o != GrammarOccur.Bottom).ToList();
        List<GrammarOccur> rows = new(cols) { GrammarOccur.Bottom };

        Console.Write("        |");
        foreach (GrammarOccur c in cols)
            Console.Write($" {FormatOccur(c),-3} |");
        Console.WriteLine();
        Console.WriteLine(new string('-', 9 + cols.Count * 6));

        foreach (GrammarOccur r in rows) {
            Console.Write($" {FormatOccur(r),-6} |");
            foreach (GrammarOccur c in cols) {
                string val = Oblow[r].Contains(c) ? "1" : " ";
                Console.Write($" {val,-3} |");
            }
            Console.WriteLine();
        }
    }

    public void PrintControlTable() {
        List<string> fCols = new(_terminals) { Bottom };
        List<string> gCols = new(_vocab);
        const int stateW = 12;
        const int fW = 3;
        const int gW = 10;

        Console.Write($"| {"Состояние",-stateW} ");
        foreach (string c in fCols)
            Console.Write($"| {c,-fW} ");
        foreach (string c in gCols)
            Console.Write($"| {c,-gW} ");
        Console.WriteLine("|");

        Console.Write("|" + new string('-', stateW + 2));
        foreach (string _ in fCols)
            Console.Write("|" + new string('-', fW + 2));
        foreach (string _ in gCols)
            Console.Write("|" + new string('-', gW + 2));
        Console.WriteLine("|");

        foreach (string s in States) {
            Console.Write($"| {s,-stateW} ");
            foreach (string c in fCols) {
                string cell = GetAction(s, c).ShortText;
                Console.Write($"| {cell,-fW} ");
            }
            foreach (string c in gCols) {
                string cell = GTable.TryGetValue((s, c), out string nxt) ? nxt : "";
                Console.Write($"| {cell,-gW} ");
            }
            Console.WriteLine("|");
        }
    }
}
