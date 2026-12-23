using System;
using System.Collections.Generic;

namespace RaGlib.Automata;

public static class FSAutomateExtensions {
    public static void PrintConfig(this FSAutomate automate, string word) {
        var rules = (List<DeltaQSigma>)automate.Delta;
        string q = automate.Q0?.symbol ?? "A";

        Console.WriteLine($"Такты работы автомата для \"{word}\":");
        for (int i = 0; i < word.Length; i++) {
            char c = word[i];
            string rem = word[i..];
            var rule = rules.Find(r => r.LHSQ.symbol == q && r.LHSS.symbol == c.ToString());
            if (rule == null) 
                break;

            string nextQ = rule.RHSQ[0].symbol;
            string tail = i + 1 < word.Length ? word[(i + 1)..] : "ε";
            Console.WriteLine($"({q}, {rem}) |- ({nextQ}, {tail})  [правило: δ({q}, {c}) = {nextQ}]");
            q = nextQ;
        }
    }
}
