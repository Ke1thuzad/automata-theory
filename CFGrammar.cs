using System;
using System.Collections.Generic;
using System.Linq;

namespace RaGsystems;

public class ProductionRule {
    public string LHS { get; }
    public List<string> RHS { get; }

    public ProductionRule(string lhs, List<string> rhs) {
        LHS = lhs;
        RHS = rhs;
    }

    public bool IsUnitRule(HashSet<string> nonTerminals) {
        return RHS.Count == 1 && nonTerminals.Contains(RHS[0]);
    }

    public override string ToString() {
        return $"{LHS} -> {string.Join("", RHS)}";
    }
}

public class LeftRecursionDetail {
    public string NonTerminal { get; }
    public string NewNonTerminal { get; }
    public List<List<string>> RecursiveRules { get; }
    public List<List<string>> NonRecursiveRules { get; }
    public List<List<string>> UpdatedRules { get; }
    public List<List<string>> NewRules { get; }

    public LeftRecursionDetail(
        string nonTerminal,
        string newNonTerminal,
        List<List<string>> recursiveRules,
        List<List<string>> nonRecursiveRules,
        List<List<string>> updatedRules,
        List<List<string>> newRules
    ) {
        NonTerminal = nonTerminal;
        NewNonTerminal = newNonTerminal;
        RecursiveRules = recursiveRules;
        NonRecursiveRules = nonRecursiveRules;
        UpdatedRules = updatedRules;
        NewRules = newRules;
    }
}

public class CFGrammar {
    public HashSet<string> Terminals { get; }
    public HashSet<string> NonTerminals { get; }
    public string StartSymbol { get; }
    public List<ProductionRule> Rules { get; }

    public CFGrammar(
        IEnumerable<string> terminals,
        IEnumerable<string> nonTerminals,
        string startSymbol,
        IEnumerable<ProductionRule> rules
    ) {
        Terminals = new HashSet<string>(terminals);
        NonTerminals = new HashSet<string>(nonTerminals);
        StartSymbol = startSymbol;
        Rules = new List<ProductionRule>(rules);
    }

    public void AddRule(string lhs, params string[] rhs) {
        Rules.Add(new ProductionRule(lhs, new List<string>(rhs)));
    }

    public Dictionary<string, HashSet<string>> FindChainPairs() {
        Dictionary<string, HashSet<string>> chainPairs = new Dictionary<string, HashSet<string>>();

        foreach (string a in NonTerminals) {
            HashSet<string> visited = new HashSet<string> { a };
            Queue<string> queue = new Queue<string>();
            queue.Enqueue(a);

            while (queue.Count > 0) {
                string current = queue.Dequeue();

                foreach (ProductionRule rule in Rules) {
                    if (rule.LHS == current && rule.IsUnitRule(NonTerminals)) {
                        string target = rule.RHS[0];
                        if (visited.Add(target)) {
                            queue.Enqueue(target);
                        }
                    }
                }
            }

            chainPairs[a] = visited;
        }

        return chainPairs;
    }

    public CFGrammar EliminateChainRules(out Dictionary<string, HashSet<string>> chainPairs) {
        chainPairs = FindChainPairs();
        List<ProductionRule> newRules = new List<ProductionRule>();
        HashSet<string> seen = new HashSet<string>();

        foreach (string a in NonTerminals) {
            HashSet<string> reachableNonTerminals = chainPairs[a];

            foreach (string b in reachableNonTerminals) {
                foreach (ProductionRule rule in Rules) {
                    if (rule.LHS == b && !rule.IsUnitRule(NonTerminals)) {
                        string key = a + "->" + string.Join("", rule.RHS);
                        if (seen.Add(key)) {
                            newRules.Add(new ProductionRule(a, new List<string>(rule.RHS)));
                        }
                    }
                }
            }
        }

        CFGrammar result = new CFGrammar(Terminals, NonTerminals, StartSymbol, newRules);
        return result.EliminateUnreachableSymbols();
    }

    public CFGrammar EliminateUnreachableSymbols() {
        HashSet<string> reachable = new HashSet<string> { StartSymbol };
        Queue<string> queue = new Queue<string>();
        queue.Enqueue(StartSymbol);

        while (queue.Count > 0) {
            string current = queue.Dequeue();

            foreach (ProductionRule rule in Rules) {
                if (rule.LHS == current) {
                    foreach (string symbol in rule.RHS) {
                        if (reachable.Add(symbol)) {
                            if (NonTerminals.Contains(symbol)) {
                                queue.Enqueue(symbol);
                            }
                        }
                    }
                }
            }
        }

        HashSet<string> newNonTerminals = new HashSet<string>(NonTerminals.Where(nt => reachable.Contains(nt)));
        HashSet<string> newTerminals = new HashSet<string>(Terminals.Where(t => reachable.Contains(t)));

        List<ProductionRule> filteredRules = Rules
            .Where(r => reachable.Contains(r.LHS) && r.RHS.All(s => reachable.Contains(s)))
            .ToList();

        return new CFGrammar(newTerminals, newNonTerminals, StartSymbol, filteredRules);
    }

    public CFGrammar EliminateLeftRecursion() => EliminateLeftRecursion(out _);

    public CFGrammar EliminateLeftRecursion(out List<LeftRecursionDetail> details) {
        details = new List<LeftRecursionDetail>();
        HashSet<string> allNonTerminals = new HashSet<string>(NonTerminals);
        List<ProductionRule> currentRules = new List<ProductionRule>(Rules);

        foreach (string a in NonTerminals) {
            List<ProductionRule> aRules = currentRules.Where(r => r.LHS == a).ToList();
            List<List<string>> recRhs = new List<List<string>>();
            List<List<string>> nonRecRhs = new List<List<string>>();

            foreach (ProductionRule r in aRules) {
                if (r.RHS.Count > 0 && r.RHS[0] == a) {
                    recRhs.Add(r.RHS.Skip(1).ToList());
                } else {
                    nonRecRhs.Add(new List<string>(r.RHS));
                }
            }

            if (recRhs.Count == 0) {
                continue;
            }

            string newNt = GetNewNonTerminalName(a, allNonTerminals);
            allNonTerminals.Add(newNt);

            HashSet<string> seenL = new HashSet<string>();
            List<List<string>> newNtRules = new List<List<string>>();
            foreach (List<string> alpha in recRhs) {
                List<string> withL = new List<string>(alpha) { newNt };
                string k1 = string.Join("", withL);
                if (seenL.Add(k1))
                    newNtRules.Add(withL);

                string k2 = string.Join("", alpha);
                if (seenL.Add(k2))
                    newNtRules.Add(new List<string>(alpha));
            }

            HashSet<string> seenA = new HashSet<string>();
            List<List<string>> updatedARules = new List<List<string>>();
            foreach (List<string> beta in nonRecRhs) {
                List<string> withL = new List<string>(beta) { newNt };
                string k1 = string.Join("", withL);
                if (seenA.Add(k1))
                    updatedARules.Add(withL);

                string k2 = string.Join("", beta);
                if (seenA.Add(k2))
                    updatedARules.Add(new List<string>(beta));
            }

            List<ProductionRule> updatedRules = new List<ProductionRule>();
            bool aInserted = false;

            foreach (ProductionRule r in currentRules) {
                if (r.LHS == a) {
                    if (!aInserted) {
                        aInserted = true;
                        foreach (List<string> rhs in updatedARules) {
                            updatedRules.Add(new ProductionRule(a, rhs));
                        }
                    }
                } else {
                    updatedRules.Add(r);
                }
            }

            foreach (List<string> rhs in newNtRules) {
                updatedRules.Add(new ProductionRule(newNt, rhs));
            }

            currentRules = updatedRules;

            List<List<string>> fullRecRules = aRules
                .Where(r => r.RHS.Count > 0 && r.RHS[0] == a)
                .Select(r => r.RHS)
                .ToList();
            List<List<string>> fullNonRecRules = aRules
                .Where(r => r.RHS.Count == 0 || r.RHS[0] != a)
                .Select(r => r.RHS)
                .ToList();

            details.Add(new LeftRecursionDetail(
                a,
                newNt,
                fullRecRules,
                fullNonRecRules,
                updatedARules,
                newNtRules
            ));
        }

        return new CFGrammar(Terminals, allNonTerminals, StartSymbol, currentRules);
    }

    private string GetNewNonTerminalName(string original, HashSet<string> existing) {
        if (original == "M" && !existing.Contains("L"))
            return "L";

        string[] candidates = { "L", "Z", "W", "K", "V", "U", "P", "Q", "R", "J", "Y", "X" };
        foreach (string c in candidates) {
            if (!existing.Contains(c) && !Terminals.Contains(c))
                return c;
        }

        int suffix = 1;
        while (existing.Contains($"{original}'{suffix}"))
            suffix++;
        return $"{original}'{suffix}";
    }

    public void Print(string name) {
        Console.WriteLine($"{name} = ⟨ T, N, P, {StartSymbol} ⟩");
        Console.WriteLine($"T: {{ {string.Join(", ", Terminals)} }}");
        Console.WriteLine($"N: {{ {string.Join(", ", NonTerminals)} }}");
        Console.WriteLine("P:");

        Dictionary<string, List<string>> grouped = new Dictionary<string, List<string>>();
        foreach (ProductionRule rule in Rules) {
            if (!grouped.ContainsKey(rule.LHS)) {
                grouped[rule.LHS] = new List<string>();
            }
            grouped[rule.LHS].Add(string.Join("", rule.RHS));
        }

        foreach (KeyValuePair<string, List<string>> pair in grouped) {
            Console.WriteLine($"  {pair.Key} -> {string.Join(" | ", pair.Value)}");
        }
    }
}