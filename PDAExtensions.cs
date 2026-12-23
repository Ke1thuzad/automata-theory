using System;
using System.Collections.Generic;
using System.Linq;
using RaGlib.Core;

namespace RaGlib.Automata;

public record StepInfo(string FromConfig, int RuleNum, string ToConfig);

public static class PDAExtensions {
    public static readonly List<(string Q, string S, string Z, List<string> Alternatives)> RulesDefinition =
        new List<(string Q, string S, string Z, List<string> Alternatives)> {
            ("q0", "ε", "S", new List<string> { "XM", "AB" }),
            ("q",  "ε", "A", new List<string> { "CD" }),
            ("q",  "ε", "C", new List<string> { "d" }),
            ("q",  "ε", "D", new List<string> { "c" }),
            ("q",  "ε", "B", new List<string> { "a" }),
            ("q",  "ε", "M", new List<string> { "YL", "c" }),
            ("q",  "ε", "L", new List<string> { "YL", "c" }),
            ("q",  "ε", "X", new List<string> { "o" }),
            ("q",  "ε", "Y", new List<string> { "c" }),
            ("q",  "a", "a", new List<string> { "ε" }),
            ("q",  "d", "d", new List<string> { "ε" }),
            ("q",  "c", "c", new List<string> { "ε" }),
            ("q",  "o", "o", new List<string> { "ε" })
        };

    public static int GetRuleNumber(string q, string s, string z) {
        for (int i = 0; i < RulesDefinition.Count; i++) {
            (string Q, string S, string Z, List<string> Alternatives) r = RulesDefinition[i];
            bool sMatch = r.S == s || (r.S == "ε" && (s == "ε" || s == "eps"));
            if (r.Q == q && sMatch && r.Z == z)
                return i + 1;
        }
        return -1;
    }

    public static bool ExecutePDA(this PDA pda, string word, out List<StepInfo> steps) {
        steps = null;
        List<DeltaQSigmaGamma> rules = (List<DeltaQSigmaGamma>)pda.Delta;

        Queue<(string state, int idx, List<string> stack, List<StepInfo> history)> queue =
            new Queue<(string state, int idx, List<string> stack, List<StepInfo> history)>();
        queue.Enqueue((pda.Q0.symbol, 0, new List<string> { "S" }, new List<StepInfo>()));

        int maxSteps = 1000;
        int count = 0;

        while (queue.Count > 0 && count++ < maxSteps) {
            (string state, int idx, List<string> stack, List<StepInfo> hist) = queue.Dequeue();

            string remInput = idx < word.Length ? word[idx..] : "ε";
            string curStack = stack.Count > 0 ? string.Join("", stack) : "ε";
            string curConfig = $"({state}, {remInput}, {curStack})";

            if (idx == word.Length && stack.Count == 0) {
                steps = hist;
                return true;
            }

            if (stack.Count == 0)
                continue;

            string top = stack[0];

            foreach (DeltaQSigmaGamma rule in rules) {
                if (rule.LHSQ.symbol != state || rule.LHSZ.symbol != top)
                    continue;

                string inSym = rule.LHSS.symbol;
                bool isEps = inSym == "ε" || inSym == "eps" || rule.LHSS.IsEpsilon();
                int ruleNum = GetRuleNumber(rule.LHSQ.symbol, isEps ? "ε" : inSym, rule.LHSZ.symbol);

                if (isEps) {
                    List<string> nextStack = new List<string>();
                    List<string> rhs = rule.RHSZ.Select(s => s.symbol).Where(s => s != "ε" && s != "eps").ToList();
                    nextStack.AddRange(rhs);
                    nextStack.AddRange(stack.Skip(1));

                    string nextRemInput = idx < word.Length ? word[idx..] : "ε";
                    string nextCurStack = nextStack.Count > 0 ? string.Join("", nextStack) : "ε";
                    string nextConfig = $"({rule.RHSQ[0].symbol}, {nextRemInput}, {nextCurStack})";

                    List<StepInfo> nextHist = new List<StepInfo>(hist) {
                        new StepInfo(curConfig, ruleNum, nextConfig)
                    };

                    queue.Enqueue((rule.RHSQ[0].symbol, idx, nextStack, nextHist));
                } else if (idx < word.Length && word[idx].ToString() == inSym) {
                    List<string> nextStack = new List<string>();
                    List<string> rhs = rule.RHSZ.Select(s => s.symbol).Where(s => s != "ε" && s != "eps").ToList();
                    nextStack.AddRange(rhs);
                    nextStack.AddRange(stack.Skip(1));

                    string nextRemInput = idx + 1 < word.Length ? word[(idx + 1)..] : "ε";
                    string nextCurStack = nextStack.Count > 0 ? string.Join("", nextStack) : "ε";
                    string nextConfig = $"({rule.RHSQ[0].symbol}, {nextRemInput}, {nextCurStack})";

                    List<StepInfo> nextHist = new List<StepInfo>(hist) {
                        new StepInfo(curConfig, ruleNum, nextConfig)
                    };

                    queue.Enqueue((rule.RHSQ[0].symbol, idx + 1, nextStack, nextHist));
                }
            }
        }

        return false;
    }

    public static void PrintConfig(this PDA pda, List<StepInfo> steps) {
        Console.WriteLine("Компактная запись распознавания:");
        Console.Write("  " + steps[0].FromConfig);
        foreach (StepInfo s in steps) {
            Console.Write($" |-{ToSuperscript(s.RuleNum)} {s.ToConfig}");
        }
        Console.WriteLine();
    }

    private static string ToSuperscript(int n) {
        string digits = n.ToString();
        char[] chars = new char[digits.Length];
        for (int i = 0; i < digits.Length; i++) {
            chars[i] = digits[i] switch {
                '0' => '⁰', '1' => '¹', '2' => '²', '3' => '³', '4' => '⁴',
                '5' => '⁵', '6' => '⁶', '7' => '⁷', '8' => '⁸', '9' => '⁹',
                _ => digits[i]
            };
        }
        return new string(chars);
    }
}
