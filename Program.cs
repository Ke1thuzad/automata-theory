using System;
using System.Collections.Generic;
using System.Linq;
using RaGlib;
using RaGlib.Core;
using RaGlib.Automata;

namespace RaGsystems;

public static class Program {
    static void Main() {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        while (true) {
            Console.WriteLine("Выберите задачу для запуска:");
            Console.WriteLine("1. [Часть 1] ДКА для паттерна [Ss5][1iI!l][1Il]ence (распознавание цепочек)");
            Console.WriteLine("2. [Часть 2] Устранение цепных правил КС-грамматики (G2 -> G3)");
            Console.WriteLine("3. [Часть 2] Устранение левой рекурсии КС-грамматики (G3 -> G4)");
            Console.WriteLine("4. [Часть 2] МП-автомат для грамматики G5 (распознавание цепочек)");
            Console.WriteLine("5. [Часть 3] Синтаксический LL(1)-анализатор (таблица M и разбор цепочек)");
            Console.WriteLine("6. [Часть 4] Синтаксический LR-анализатор для G_GNF (OBLOW, таблицы g(X), f(u) и разбор цепочек)");
            Console.WriteLine("0. Выход");
            Console.Write("Ваш выбор: ");

            string choice = Console.ReadLine();

            if (string.IsNullOrEmpty(choice) || choice == "0")
                break;

            Console.WriteLine();

            switch (choice) {
                case "1":
                    RunDFAMode();
                    break;
                case "2":
                    RunChainRuleMode();
                    break;
                case "3":
                    RunLeftRecursionMode();
                    break;
                case "4":
                    RunPDAMode();
                    break;
                case "5":
                    RunLL1Mode();
                    break;
                case "6":
                    RunLRMode();
                    break;
                default:
                    Console.WriteLine("Неверный выбор. Попробуйте снова.");
                    break;
            }

            Console.WriteLine();
        }
    }

    static void RunDFAMode() {
        FSAutomate automate = BuildDFA();
        automate.DebugAuto();

        Console.WriteLine("\nДля возврата в главное меню нажмите Enter без ввода строки.\n");

        while (true) {
            Console.Write("Введите входную цепочку (например, silence, 5!lence): ");
            string input = Console.ReadLine();

            if (string.IsNullOrEmpty(input))
                break;

            if (InterpretString(input, automate, 7, out string matched)) {
                Console.WriteLine("Автомат успешно распознал данную цепочку.\n");
                automate.PrintConfig(matched);
            } else {
                Console.WriteLine("Автомат не распознал данную цепочку.");
            }

            Console.WriteLine();
        }
    }

    static bool InterpretString(string word, FSAutomate automate, int patternLength, out string matched) {
        for (int i = 0; i < word.Length - patternLength + 1; i++) {
            string slice = word[i..(i + patternLength)];
            if (automate.Execute_FSA(slice)) {
                matched = slice;
                return true;
            }
        }

        matched = null;
        return false;
    }

    static FSAutomate BuildDFA() {
        FSAutomate automate = new FSAutomate(
            ["A", "B", "C", "D", "E", "F", "G", "H"],
            ["S", "s", "5", "1", "i", "I", "!", "l", "e", "n", "c"],
            ["H"],
            "A"
        );

        automate.AddRule("A", "S", "B");
        automate.AddRule("A", "s", "B");
        automate.AddRule("A", "5", "B");
        automate.AddRule("B", "1", "C");
        automate.AddRule("B", "i", "C");
        automate.AddRule("B", "I", "C");
        automate.AddRule("B", "!", "C");
        automate.AddRule("B", "l", "C");
        automate.AddRule("C", "1", "D");
        automate.AddRule("C", "I", "D");
        automate.AddRule("C", "l", "D");
        automate.AddRule("D", "e", "E");
        automate.AddRule("E", "n", "F");
        automate.AddRule("F", "c", "G");
        automate.AddRule("G", "e", "H");

        return automate;
    }

    static void RunPDAMode() {
        PDA automate = BuildPDA();
        PrintPDARules();

        Console.WriteLine("\nДля возврата в главное меню нажмите Enter без ввода строки.\n");

        while (true) {
            Console.Write("Введите входную цепочку (например, dca или oc, occ): ");
            string input = Console.ReadLine();

            if (string.IsNullOrEmpty(input))
                break;

            if (automate.ExecutePDA(input, out List<StepInfo> trace)) {
                Console.WriteLine("Автомат успешно распознал данную цепочку.\n");
                automate.PrintConfig(trace);
            } else {
                Console.WriteLine("Автомат не распознал данную цепочку.");
            }

            Console.WriteLine();
        }
    }

    static void RunChainRuleMode() {
        CFGrammar g2 = BuildGrammarG2();

        Console.WriteLine("================ ИСХОДНАЯ ГРАММАТИКА G2 ================");
        g2.Print("G2");
        Console.WriteLine();

        Console.WriteLine("================ УСТРАНЕНИЕ ЦЕПНЫХ ПРАВИЛ ================");
        Dictionary<string, HashSet<string>> chainPairs;
        CFGrammar g3 = g2.EliminateChainRules(out chainPairs);

        Console.WriteLine("Найденные множества цепной достижимости N^A:");
        foreach (KeyValuePair<string, HashSet<string>> pair in chainPairs) {
            Console.WriteLine($"  N^{pair.Key} = {{ {string.Join(", ", pair.Value)} }}");
        }
        Console.WriteLine();

        Console.WriteLine("Цепные пары (A, B), где A != B:");
        int chainCount = 0;
        foreach (KeyValuePair<string, HashSet<string>> pair in chainPairs) {
            foreach (string target in pair.Value) {
                if (pair.Key != target) {
                    Console.WriteLine($"  ({pair.Key}, {target})");
                    chainCount++;
                }
            }
        }
        if (chainCount == 0)
            Console.WriteLine("  Цепных пар нет.");
        Console.WriteLine();

        Console.WriteLine("================ РЕЗУЛЬТИРУЮЩАЯ ГРАММАТИКА G3 ================");
        g3.Print("G3");
        Console.WriteLine();

        Console.WriteLine("Нажмите Enter для возврата в главное меню...");
        Console.ReadLine();
    }

    static void RunLeftRecursionMode() {
        CFGrammar g3 = BuildGrammarG3();

        Console.WriteLine("================ ИСХОДНАЯ ГРАММАТИКА G3 ================");
        g3.Print("G3");
        Console.WriteLine();

        Console.WriteLine("================ УСТРАНЕНИЕ ЛЕВОЙ РЕКУРСИИ ================");
        List<LeftRecursionDetail> details;
        CFGrammar g4 = g3.EliminateLeftRecursion(out details);

        if (details.Count == 0) {
            Console.WriteLine("Правил с левой рекурсией не обнаружено.");
        } else {
            foreach (LeftRecursionDetail d in details) {
                string allRulesStr = string.Join(" | ", d.RecursiveRules.Concat(d.NonRecursiveRules).Select(r => string.Join("", r)));
                Console.WriteLine($"Найдем правило с левой рекурсией: {d.NonTerminal} -> {allRulesStr}.");
                Console.WriteLine();
                Console.WriteLine($"Введем новый нетерминал {d.NewNonTerminal}, который описывает любой \"хвост\" {d.NonTerminal}:");
                foreach (List<string> r in d.NewRules) {
                    Console.WriteLine($"  {d.NewNonTerminal} -> {string.Join("", r)}");
                }
                Console.WriteLine();
                Console.WriteLine($"Заменим в рекурсивном правиле для {d.NonTerminal} правую часть через {d.NewNonTerminal} и все нерекурсивные правила так, чтобы генерируемый язык не изменился:");
                Console.WriteLine($"  {d.NonTerminal} -> {string.Join(" | ", d.UpdatedRules.Select(r => string.Join("", r)))}");
                Console.WriteLine();
            }
            Console.WriteLine("Пополним множество нетерминалов в новой грамматике.");
        }
        Console.WriteLine();

        Console.WriteLine("================ РЕЗУЛЬТИРУЮЩАЯ ГРАММАТИКА G4 ================");
        g4.Print("G4");
        Console.WriteLine();

        Console.WriteLine("Нажмите Enter для возврата в главное меню...");
        Console.ReadLine();
    }

    static PDA BuildPDA() {
        PDA pda = new PDA(
            new List<Symbol> { "q0", "q" },
            new List<Symbol> { "a", "d", "c", "o" },
            new List<Symbol> { "S", "A", "B", "C", "D", "M", "L", "X", "Y", "a", "d", "c", "o" },
            "q0",
            "S",
            new List<Symbol> { "q" }
        );

        pda.addDeltaRule("q0", "ε", "S", new List<Symbol> { "q" }, new List<Symbol> { "X", "M" });
        pda.addDeltaRule("q0", "ε", "S", new List<Symbol> { "q" }, new List<Symbol> { "A", "B" });
        pda.addDeltaRule("q", "ε", "A", new List<Symbol> { "q" }, new List<Symbol> { "C", "D" });
        pda.addDeltaRule("q", "ε", "C", new List<Symbol> { "q" }, new List<Symbol> { "d" });
        pda.addDeltaRule("q", "ε", "D", new List<Symbol> { "q" }, new List<Symbol> { "c" });
        pda.addDeltaRule("q", "ε", "B", new List<Symbol> { "q" }, new List<Symbol> { "a" });
        pda.addDeltaRule("q", "ε", "M", new List<Symbol> { "q" }, new List<Symbol> { "Y", "L" });
        pda.addDeltaRule("q", "ε", "M", new List<Symbol> { "q" }, new List<Symbol> { "c" });
        pda.addDeltaRule("q", "ε", "L", new List<Symbol> { "q" }, new List<Symbol> { "Y", "L" });
        pda.addDeltaRule("q", "ε", "L", new List<Symbol> { "q" }, new List<Symbol> { "c" });
        pda.addDeltaRule("q", "ε", "X", new List<Symbol> { "q" }, new List<Symbol> { "o" });
        pda.addDeltaRule("q", "ε", "Y", new List<Symbol> { "q" }, new List<Symbol> { "c" });
        pda.addDeltaRule("q", "a", "a", new List<Symbol> { "q" }, new List<Symbol> { "ε" });
        pda.addDeltaRule("q", "d", "d", new List<Symbol> { "q" }, new List<Symbol> { "ε" });
        pda.addDeltaRule("q", "c", "c", new List<Symbol> { "q" }, new List<Symbol> { "ε" });
        pda.addDeltaRule("q", "o", "o", new List<Symbol> { "q" }, new List<Symbol> { "ε" });

        return pda;
    }

    static void PrintPDARules() {
        Console.WriteLine("Спроектированный МП-автомат для грамматики G5:");
        Console.WriteLine("Q:  {q0, q}");
        Console.WriteLine("Σ:  {a, d, c, o}");
        Console.WriteLine("Г:  {S, A, B, C, D, M, L, X, Y, a, d, c, o}");
        Console.WriteLine("z0: S, допуск: опустошением магазина\n");
        Console.WriteLine("Функция переходов δ (13 правил):");
        for (int i = 0; i < PDAExtensions.RulesDefinition.Count; i++) {
            (string Q, string S, string Z, List<string> Alternatives) r = PDAExtensions.RulesDefinition[i];
            string rhss = string.Join(", ", r.Alternatives.Select(alt => $"(q, {alt})"));
            Console.WriteLine($"  {i + 1,2}. δ({r.Q}, {r.S}, {r.Z}) = {{{rhss}}}");
        }
    }

    static CFGrammar BuildGrammarG2() {
        CFGrammar g = new CFGrammar(
            new List<string> { "a", "d", "c", "o" },
            new List<string> { "S", "A", "B", "C", "D", "Y", "M" },
            "S",
            new List<ProductionRule>()
        );

        g.AddRule("S", "o", "M");
        g.AddRule("S", "A", "B");
        g.AddRule("A", "C", "D");
        g.AddRule("C", "d");
        g.AddRule("D", "c");
        g.AddRule("B", "Y");
        g.AddRule("Y", "a");
        g.AddRule("M", "M", "c");
        g.AddRule("M", "c");

        return g;
    }

    static CFGrammar BuildGrammarG3() {
        CFGrammar g = new CFGrammar(
            new List<string> { "a", "d", "c", "o" },
            new List<string> { "S", "A", "B", "C", "D", "M" },
            "S",
            new List<ProductionRule>()
        );

        g.AddRule("S", "o", "M");
        g.AddRule("S", "A", "B");
        g.AddRule("A", "C", "D");
        g.AddRule("C", "d");
        g.AddRule("D", "c");
        g.AddRule("B", "a");
        g.AddRule("M", "M", "c");
        g.AddRule("M", "c");

        return g;
    }

    static void RunLL1Mode() {
        CFGrammar grammar = BuildGrammarLL1();
        LL1Parser parser = new LL1Parser(grammar);

        if (parser.Conflicts.Count > 0) {
            Console.WriteLine("Обнаружены LL(1)-конфликты:");
            foreach (string c in parser.Conflicts)
                Console.WriteLine("  " + c);
            Console.WriteLine();
        }

        Console.WriteLine("================ УПРАВЛЯЮЩАЯ ТАБЛИЦА M ================");
        parser.PrintTable();
        Console.WriteLine();

        Console.WriteLine("Для возврата в главное меню нажмите Enter без ввода строки.\n");

        while (true) {
            Console.Write("Введите входную цепочку (например, occc, oc, dca): ");
            string input = Console.ReadLine();

            if (string.IsNullOrEmpty(input))
                break;

            bool accepted = parser.Parse(input, out List<LL1Step> steps, out List<int> rules, out string error);

            if (steps.Count > 0) {
                Console.WriteLine("\nТакты работы LL(1)-анализатора:");
                Console.WriteLine($"  {"Текущая конфигурация",-30} | Значение M");
                Console.WriteLine("  " + new string('-', 62));
                foreach (LL1Step step in steps) {
                    Console.WriteLine($"  {step.Configuration,-30} | {step.ActionText}");
                }
                Console.WriteLine();
            }

            if (accepted) {
                List<string> derivation = parser.BuildLeftmostDerivation(rules);
                Console.WriteLine($"Допуск: цепочка \"{input}\" принадлежит языку L(G).");
                Console.WriteLine($"Последовательность правил (выходная лента): {string.Join(", ", rules)}");
                Console.WriteLine($"Левый вывод: {string.Join(" -> ", derivation)}");
            } else {
                Console.WriteLine($"Не допуск: цепочка \"{input}\" не принадлежит языку L(G).");
                if (!string.IsNullOrEmpty(error))
                    Console.WriteLine($"Причина: {error}");
            }

            Console.WriteLine();
        }
    }

    static CFGrammar BuildGrammarLL1() {
        CFGrammar g = new CFGrammar(
            new List<string> { "a", "d", "c", "o" },
            new List<string> { "S", "B", "D", "M", "L", "M'", "L'" },
            "S",
            new List<ProductionRule>()
        );

        g.AddRule("S", "o", "M");
        g.AddRule("S", "d", "D", "B");
        g.AddRule("D", "c");
        g.AddRule("B", "a");
        g.AddRule("M'", "L");
        g.AddRule("M'", "ε");
        g.AddRule("L'", "L");
        g.AddRule("L'", "ε");
        g.AddRule("M", "c", "M'");
        g.AddRule("L", "c", "L'");

        return g;
    }

    static void RunLRMode() {
        CFGrammar grammar = BuildGrammarGNF();
        LRParser parser = new LRParser(grammar);

        Console.WriteLine("================ МАТРИЦА ОТНОШЕНИЯ OBLOW ================");
        parser.PrintOblowMatrix();
        Console.WriteLine();

        if (parser.Conflicts.Count > 0) {
            Console.WriteLine("Обнаружены конфликты:");
            foreach (string c in parser.Conflicts)
                Console.WriteLine("  " + c);
            Console.WriteLine();
        }

        Console.WriteLine("================ УПРАВЛЯЮЩАЯ ТАБЛИЦА M = [f(u), g(X)] ================");
        parser.PrintControlTable();
        Console.WriteLine();

        Console.WriteLine("Для возврата в главное меню нажмите Enter без ввода строки.\n");

        while (true) {
            Console.Write("Введите входную цепочку (например, occc, oc, dca): ");
            string input = Console.ReadLine();

            if (string.IsNullOrEmpty(input))
                break;

            bool accepted = parser.Parse(input, out List<LRStep> steps, out List<int> rules, out string error);

            if (steps.Count > 0) {
                Console.WriteLine("\nТакты работы LR-анализатора:");
                Console.WriteLine($"  {"Конфигурация",-42} | {"Действие f(u)",-25} | Переход g(X)");
                Console.WriteLine("  " + new string('-', 88));
                foreach (LRStep step in steps)
                    Console.WriteLine($"  {step.Configuration,-42} | {step.ActionText,-25} | {step.TransitionText}");
                Console.WriteLine();
            }

            if (accepted) {
                List<string> derivation = parser.BuildRightmostDerivation(rules);
                List<int> forward = new(rules);
                forward.Reverse();
                Console.WriteLine($"Допуск: цепочка \"{input}\" принадлежит языку L(G_GNF).");
                Console.WriteLine($"Выходная лента π (обращённый правый разбор): {string.Join("", rules)}");
                Console.WriteLine($"Правый вывод ({string.Join(", ", forward)}): {string.Join(" -> ", derivation)}");
            } else {
                Console.WriteLine($"Не допуск: цепочка \"{input}\" не принадлежит языку L(G_GNF).");
                if (!string.IsNullOrEmpty(error))
                    Console.WriteLine($"Причина: {error}");
            }

            Console.WriteLine();
        }
    }

    static CFGrammar BuildGrammarGNF() {
        CFGrammar g = new CFGrammar(
            new List<string> { "a", "d", "c", "o" },
            new List<string> { "S", "B", "D", "M", "L" },
            "S",
            new List<ProductionRule>()
        );

        g.AddRule("S", "o", "M");
        g.AddRule("S", "d", "D", "B");
        g.AddRule("D", "c");
        g.AddRule("B", "a");
        g.AddRule("M", "c", "L");
        g.AddRule("M", "c");
        g.AddRule("L", "c", "L");
        g.AddRule("L", "c");

        return g;
    }
}
