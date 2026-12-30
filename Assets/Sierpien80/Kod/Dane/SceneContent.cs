using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Krok przebiegu etapu: kwestia albo zdarzenie i warunki, na które czeka.</summary>
    public sealed class ScriptStep
    {
        public readonly string Line;
        public readonly string Cue;
        public readonly string WaitsFor;
        public readonly string WhenAsked;
        public readonly float AfterS;

        public ScriptStep(Json json)
        {
            Line = json["kwestia"].TextOr(null);
            Cue = json["zdarzenie"].TextOr(null);
            WaitsFor = json["czekaj_na"].TextOr(null);
            WhenAsked = json["gdy_zapyta"].TextOr(null);
            AfterS = json["po_s"].NumberOr(0);
        }
    }

    public sealed class Stage
    {
        public readonly string Id;
        public readonly string Place;
        public readonly string Instruction;
        public readonly string EndsWhen;
        public readonly float LimitS;
        public readonly IReadOnlyList<ScriptStep> Steps;

        public Stage(Json json)
        {
            Id = json["id"].Text;
            Place = json["miejsce"].TextOr(null);
            Instruction = json["polecenie"].TextOr(null);
            EndsWhen = json["dalej_gdy"].TextOr(null);
            LimitS = json["limit_s"].NumberOr(float.PositiveInfinity);
            Steps = json["przebieg"].Select(step => new ScriptStep(step)).ToList();
        }
    }

    public sealed class Line
    {
        public readonly string Id;
        public readonly string Role;
        public readonly string Text;
        public readonly float LengthS;
        public readonly float[] SubtitleStartsS;

        public Line(Json json)
        {
            Id = json["id"].Text;
            Role = json["rola"].Text;
            Text = json["tekst"].Text;
            LengthS = json["czas_s"].NumberOr(Text.Length / 15f);
            SubtitleStartsS = json["napisy_od_s"].Exists ? json["napisy_od_s"].Numbers() : null;
        }
    }

    /// <summary>Treść sceny z plików scena1.json i scena2.json, tych samych co w Wersji B.</summary>
    public sealed class SceneContent
    {
        private static readonly Dictionary<int, SceneContent> Loaded = new Dictionary<int, SceneContent>();

        public readonly int Number;
        public readonly Json Json;
        public readonly float HintAfterS;
        public readonly float RepeatAfterS;
        public readonly IReadOnlyList<Stage> Stages;
        public readonly IReadOnlyDictionary<string, Line> Lines;
        public readonly IReadOnlyList<string> Buttons;

        private SceneContent(int number)
        {
            Number = number;
            Json = Read("scena" + number);
            HintAfterS = Json["podpowiedz_po_s"].Number;
            RepeatAfterS = Json["powtorka_po_s"].Number;
            Stages = Json["etapy"].Select(stage => new Stage(stage)).ToList();
            Lines = Json["kwestie"].Select(line => new Line(line)).ToDictionary(line => line.Id);
            Buttons = Json["plansza"]["przyciski"].Select(button => button.Exists ? button.Text : "").ToList();
        }

        public static SceneContent Get(int number)
        {
            if (!Loaded.TryGetValue(number, out SceneContent content))
            {
                content = new SceneContent(number);
                Loaded[number] = content;
            }
            return content;
        }

        private static Json Read(string name)
        {
            TextAsset asset = Resources.Load<TextAsset>("Dane/" + name);
            return Json.Parse(asset.text);
        }
    }
}
