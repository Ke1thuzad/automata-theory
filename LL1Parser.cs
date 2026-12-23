using System;
using System.Collections.Generic;
using System.Linq;

namespace RaGsystems;

public enum LL1ActionKind {
    Error,
    Rule,
    Pop,
    Accept
}

public sealed record LL1Action(LL1ActionKind Kind, int RuleNumber = 0, List<string> Rhs = null) {
    public static readonly LL1Action ErrorAction = new(LL1ActionKind.Error);
    public static readonly LL1Action PopAction = new(LL1ActionKind.Pop);
    public static readonly LL1Action AcceptAction = new(LL1ActionKind.Accept);

    public override string ToString() => Kind switch {
        LL1ActionKind.Rule => $"{FormatRhs(Rhs)}, {RuleNumber}",
        LL1ActionKind.Pop => "ВЫБРОС",
        LL1ActionKind.Accept => "ДОПУСК",
        _ => ""
    };

    public string FormatLookup(string row, string col) => Kind switch {
        LL1ActionKind.Rule => $"M({row}, {col}) = ({FormatRhs(Rhs)}, {RuleNumber})",
        LL1ActionKind.Pop => $"M({row}, {col}) = ВЫБРОС",
        LL1ActionKind.Accept => $"M({row}, {col}) = ДОПУСК",
        _ => $"M({row}, {col}) = ОШИБКА"
    };

    private static string FormatRhs(List<string> rhs) =>
        rhs == null || rhs.Count == 0 ? LL1Parser.Epsilon : string.Join("", rhs);
}

public sealed record LL1Step(string Configuration, string ActionText);

public sealed class LL1Parser {
    public const string Epsilon = "ε";
    public const string Bottom = "⊥";

    public CFGrammar Grammar { get; }
    public Dictionary<string, HashSet<string>> First { get; } = new();
    public Dictionary<string, HashSet<string>> Follow { get; } = new();
    public Dictionary<(string Row, string Col), LL1Action> Table { get; } = new();
    public List<string> Conflicts { get; } = new();

    private readonly List<string> _nonTerminals;
    private readonly List<string> _terminals;

    public LL1Parser(CFGrammar grammar) {
        Grammar = grammar ?? throw new ArgumentNullException(nameof(grammar));
        _nonTerminals = OrderNonTerminals(grammar);
        _terminals = grammar.Terminals.ToList();

        ComputeFirst();
        ComputeFollow();
        BuildTable();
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

    private static bool IsEpsilonRule(ProductionRule rule) =>
        rule.RHS.Count == 0 || (rule.RHS.Count == 1 && (rule.RHS[0] == Epsilon || rule.RHS[0] == ""));

    public HashSet<string> ComputeFirstOfSequence(IReadOnlyList<string> seq) {
        HashSet<string> result = new();
        if (seq.Count == 0 || (seq.Count == 1 && (seq[0] == Epsilon || seq[0] == ""))) {
            result.Add(Epsilon);
            return result;
        }

        bool allNullable = true;
        foreach (string sym in seq) {
            if (sym == Epsilon || sym == "")
                continue;

            if (Grammar.Terminals.Contains(sym)) {
                result.Add(sym);
                allNullable = false;
                break;
            }

            if (First.TryGetValue(sym, out HashSet<string> symFirst)) {
                foreach (string s in symFirst) {
                    if (s != Epsilon)
                        result.Add(s);
                }
                if (!symFirst.Contains(Epsilon)) {
                    allNullable = false;
                    break;
                }
            } else {
                allNullable = false;
                break;
            }
        }

        if (allNullable)
            result.Add(Epsilon);

        return result;
    }

    private void ComputeFirst() {
        foreach (string nt in _nonTerminals)
            First[nt] = new HashSet<string>();

        bool changed = true;
        while (changed) {
            changed = false;
            foreach (ProductionRule rule in Grammar.Rules) {
                HashSet<string> rhsFirst = ComputeFirstOfSequence(rule.RHS);
                foreach (string sym in rhsFirst) {
                    if (First[rule.LHS].Add(sym))
                        changed = true;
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
                if (IsEpsilonRule(rule))
                    continue;

                for (int i = 0; i < rule.RHS.Count; i++) {
                    string sym = rule.RHS[i];
                    if (!Grammar.NonTerminals.Contains(sym))
                        continue;

                    List<string> tail = rule.RHS.Skip(i + 1).ToList();
                    HashSet<string> tailFirst = ComputeFirstOfSequence(tail);

                    foreach (string s in tailFirst) {
                        if (s != Epsilon && Follow[sym].Add(s))
                            changed = true;
                    }

                    if (tailFirst.Contains(Epsilon)) {
                        foreach (string s in Follow[rule.LHS]) {
                            if (Follow[sym].Add(s))
                                changed = true;
                        }
                    }
                }
            }
        }
    }

    private void BuildTable() {
        for (int i = 0; i < Grammar.Rules.Count; i++) {
            ProductionRule rule = Grammar.Rules[i];
            int ruleNum = i + 1;
            List<string> rhsClean = IsEpsilonRule(rule) ? new List<string>() : new List<string>(rule.RHS);
            LL1Action action = new(LL1ActionKind.Rule, ruleNum, rhsClean);

            HashSet<string> firstAlpha = ComputeFirstOfSequence(rule.RHS);
            foreach (string a in firstAlpha) {
                if (a != Epsilon)
                    SetTableCell(rule.LHS, a, action);
            }

            if (firstAlpha.Contains(Epsilon)) {
                foreach (string b in Follow[rule.LHS]) {
                    string col = b == Bottom ? Epsilon : b;
                    SetTableCell(rule.LHS, col, action);
                }
            }
        }

        foreach (string t in _terminals)
            Table[(t, t)] = LL1Action.PopAction;

        Table[(Bottom, Epsilon)] = LL1Action.AcceptAction;
    }

    private void SetTableCell(string row, string col, LL1Action action) {
        (string row, string col) key = (row, col);
        if (Table.TryGetValue(key, out LL1Action existing)) {
            Conflicts.Add($"Конфликт в M[{row}, {col}]: ({existing}) и ({action})");
            return;
        }
        Table[key] = action;
    }

    public LL1Action GetAction(string row, string col) =>
        Table.TryGetValue((row, col), out LL1Action action) ? action : LL1Action.ErrorAction;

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

    public bool Parse(string input, out List<LL1Step> steps, out List<int> derivationRules, out string error) {
        steps = new List<LL1Step>();
        derivationRules = new List<int>();
        error = null;

        if (!TryTokenize(input, out List<string> tokens, out error))
            return false;

        List<string> stack = new() { Grammar.StartSymbol, Bottom };
        int pos = 0;
        const int maxSteps = 1000;

        for (int iter = 0; iter < maxSteps; iter++) {
            string remInput = pos < tokens.Count ? string.Join("", tokens.Skip(pos)) : Epsilon;
            string stackStr = string.Join("", stack);
            string outputStr = derivationRules.Count == 0 ? Epsilon : string.Join(" ", derivationRules);
            string config = $"({remInput}, {stackStr}, {outputStr})";

            string top = stack[0];
            string lookahead = pos < tokens.Count ? tokens[pos] : Epsilon;
            LL1Action action = GetAction(top, lookahead);

            steps.Add(new LL1Step(config, action.FormatLookup(top, lookahead)));

            switch (action.Kind) {
                case LL1ActionKind.Accept:
                    return true;

                case LL1ActionKind.Pop:
                    stack.RemoveAt(0);
                    pos++;
                    break;

                case LL1ActionKind.Rule:
                    stack.RemoveAt(0);
                    if (action.Rhs != null && action.Rhs.Count > 0)
                        stack.InsertRange(0, action.Rhs);
                    derivationRules.Add(action.RuleNumber);
                    break;

                default:
                    error = $"Ошибка разбора в клетке M({top}, {lookahead}).";
                    return false;
            }
        }

        error = "Превышен лимит шагов разбора.";
        return false;
    }

    public List<string> BuildLeftmostDerivation(List<int> ruleNumbers) {
        List<string> current = new() { Grammar.StartSymbol };
        List<string> derivation = new() { string.Join("", current) };

        foreach (int num in ruleNumbers) {
            ProductionRule rule = Grammar.Rules[num - 1];
            int ntIndex = current.FindIndex(s => s == rule.LHS);
            if (ntIndex < 0)
                break;

            current.RemoveAt(ntIndex);
            if (!IsEpsilonRule(rule))
                current.InsertRange(ntIndex, rule.RHS);

            derivation.Add(current.Count == 0 ? Epsilon : string.Join("", current));
        }

        return derivation;
    }

    public void PrintFirstAndFollow() {
        Console.WriteLine("Множества FIRST (для нетерминалов):");
        foreach (string nt in _nonTerminals)
            Console.WriteLine($"  FIRST({nt}) = {{ {string.Join(", ", First[nt])} }}");

        Console.WriteLine("\nМножества FIRST (для правых частей правил):");
        for (int i = 0; i < Grammar.Rules.Count; i++) {
            ProductionRule r = Grammar.Rules[i];
            string rhsText = IsEpsilonRule(r) ? Epsilon : string.Join("", r.RHS);
            HashSet<string> firstRhs = ComputeFirstOfSequence(r.RHS);
            Console.WriteLine($"  p{i + 1}: {r.LHS} -> {rhsText,-5} | FIRST({rhsText}) = {{ {string.Join(", ", firstRhs)} }}");
        }

        Console.WriteLine("\nМножества FOLLOW:");
        foreach (string nt in _nonTerminals)
            Console.WriteLine($"  FOLLOW({nt}) = {{ {string.Join(", ", Follow[nt])} }}");
    }

    public void PrintTable() {
        List<string> cols = new(_terminals) { Epsilon };
        List<string> rows = new();
        rows.AddRange(_nonTerminals);
        rows.AddRange(_terminals);
        rows.Add(Bottom);

        const int colWidth = 10;
        const int firstColWidth = 5;

        void PrintSeparator() {
            Console.Write("+" + new string('-', firstColWidth + 2));
            foreach (string _ in cols)
                Console.Write("+" + new string('-', colWidth + 2));
            Console.WriteLine("+");
        }

        PrintSeparator();
        Console.Write($"| {"",firstColWidth} ");
        foreach (string c in cols)
            Console.Write($"| {c,-colWidth} ");
        Console.WriteLine("|");
        PrintSeparator();

        foreach (string r in rows) {
            Console.Write($"| {r,-firstColWidth} ");
            foreach (string c in cols) {
                string cell = GetAction(r, c).ToString();
                Console.Write($"| {cell,-colWidth} ");
            }
            Console.WriteLine("|");
            PrintSeparator();
        }
    }
}
