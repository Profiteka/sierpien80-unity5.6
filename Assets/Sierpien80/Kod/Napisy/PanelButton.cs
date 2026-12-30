using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Przycisk wybierany promieniem z dłoni. Działa po puszczeniu spustu nad przyciskiem,
    /// bez względu na to, jak długo spust był wciśnięty.
    /// </summary>
    public sealed class PanelButton
    {
        private const float OutlineM = 0.008f;
        private const float HoverScale = 1.04f;
        private static readonly Color Pressed = new Color(0.72f, 0.72f, 0.72f);

        /// <summary>Nazwa rysunku, na przykład „przycisk/dalej”.</summary>
        public readonly string Name;
        public readonly Transform Root;
        public readonly Vector2 Size;
        private readonly Action onSelect;
        private readonly GameObject outline;
        private readonly Material plate;

        public PanelButton(Transform parent, string picture, Action onSelect)
        {
            this.onSelect = onSelect;
            Name = picture;
            Size = Pictures.SizeOf(picture);
            Root = new GameObject("Przycisk " + picture).transform;
            Root.SetParent(parent, false);
            outline = Scenery.AddRenderer(Root, "Obwodka", Shapes.Plate(Size.x + 2 * OutlineM, Size.y + 2 * OutlineM, 0.02f + OutlineM), Materials.Panel(Texture2D.whiteTexture, false, 2));
            outline.GetComponent<MeshRenderer>().sharedMaterial.SetColor("_Tint", Palette.Ink);
            outline.transform.localPosition = new Vector3(0, 0, 0.004f);
            plate = Pictures.AddPanel(Root, picture, 3).GetComponent<MeshRenderer>().sharedMaterial;
            Refresh(false, false);
        }

        public void Select() => onSelect();

        public void Refresh(bool isPointed, bool isPressed)
        {
            outline.SetActive(isPointed);
            Root.localScale = Vector3.one * (isPointed ? HoverScale : 1);
            plate.SetColor("_Tint", isPressed ? Pressed : Color.white);
        }

        /// <summary>Odległość od początku promienia do przycisku albo <c>null</c>, gdy promień go mija.</summary>
        public float? HitBy(Ray ray)
        {
            if (!Root.gameObject.activeInHierarchy)
            {
                return null;
            }
            Vector3 from = Root.InverseTransformPoint(ray.origin);
            Vector3 way = Root.InverseTransformDirection(ray.direction);
            // Przycisk stoi przodem do −Z i działa tylko od przodu.
            if (from.z >= 0 || way.z <= 0.01f)
            {
                return null;
            }
            float distance = -from.z / way.z;
            Vector3 hit = from + way * distance;
            return Mathf.Abs(hit.x) <= Size.x / 2 && Mathf.Abs(hit.y) <= Size.y / 2 ? distance : (float?)null;
        }
    }

    /// <summary>Promienie z obu dłoni i to, na co wskazują. Promień widać tylko wtedy, gdy trafia w przycisk albo gdy jest co wybierać.</summary>
    public sealed class ButtonPointer
    {
        private const float IdleBeamM = 0.5f;

        private readonly PlayerRig rig;
        private readonly List<PanelButton> buttons = new List<PanelButton>();
        private readonly Transform[] beams = new Transform[2];
        private readonly Transform[] dots = new Transform[2];
        private readonly PanelButton[] pointed = new PanelButton[2];
        private readonly PanelButton[] pressed = new PanelButton[2];

        public ButtonPointer(Transform parent, PlayerRig rig)
        {
            this.rig = rig;
            Material beam = Materials.Panel(Texture2D.whiteTexture, false, 6);
            beam.SetColor("_Tint", new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.75f));
            for (int i = 0; i < beams.Length; i++)
            {
                beams[i] = Scenery.AddRenderer(parent, "Promien " + i, Shapes.Tube(1, 0.0012f, 0.0024f, 6), beam).transform;
                dots[i] = Scenery.AddRenderer(parent, "Kropka " + i, Shapes.Sphere(0.007f, 6, 10), beam).transform;
            }
        }

        /// <summary>Czy na scenie jest plansza z wyborem. Wtedy promień widać zawsze.</summary>
        public bool IsChoosing { get; set; }

        /// <summary>Dłoń, która wskazuje przycisk.</summary>
        public bool IsPointing(Hand hand) => pointed[(int)hand.Side] != null;

        public PanelButton Find(string name) => buttons.Find(button => button.Name == name);

        public PanelButton Add(PanelButton button)
        {
            buttons.Add(button);
            return button;
        }

        public void Update()
        {
            foreach (Hand hand in rig.Hands)
            {
                int side = (int)hand.Side;
                float? distance = null;
                PanelButton found = null;
                if (hand.IsTracked)
                {
                    foreach (PanelButton button in buttons)
                    {
                        float? hit = button.HitBy(hand.Aim);
                        if (hit < (distance ?? 5f))
                        {
                            distance = hit;
                            found = button;
                        }
                    }
                }
                pointed[side] = found;
                if (hand.WasTriggerPressed)
                {
                    pressed[side] = found;
                    if (found != null)
                    {
                        hand.Pulse(Haptic.Press);
                    }
                }
                ShowBeam(side, hand, distance);
            }
            foreach (PanelButton button in buttons)
            {
                button.Refresh(pointed[0] == button || pointed[1] == button, (pressed[0] == button && pointed[0] == button) || (pressed[1] == button && pointed[1] == button));
            }
            foreach (Hand hand in rig.Hands)
            {
                int side = (int)hand.Side;
                if (!hand.WasTriggerReleased)
                {
                    continue;
                }
                PanelButton chosen = pressed[side];
                pressed[side] = null;
                if (chosen != null && chosen == pointed[side])
                {
                    chosen.Select();
                    return;
                }
            }
        }

        private void ShowBeam(int side, Hand hand, float? distance)
        {
            bool isVisible = hand.IsTracked && (distance.HasValue || IsChoosing);
            beams[side].gameObject.SetActive(isVisible);
            dots[side].gameObject.SetActive(distance.HasValue);
            if (isVisible)
            {
                beams[side].SetPositionAndRotation(hand.Aim.origin, Quaternion.LookRotation(hand.Aim.direction));
                beams[side].localScale = new Vector3(1, 1, distance ?? IdleBeamM);
                dots[side].position = hand.Aim.GetPoint(distance ?? 0);
            }
        }
    }

    /// <summary>Plansza końcowa sceny na wprost gracza: fakty i fikcja, a pod nimi przyciski.</summary>
    public static class EndBoard
    {
        public const float DistanceM = 1.2f;
        public const float AboveEyesM = 0.06f;
        private const float GapM = 0.03f;

        /// <summary>
        /// Układa planszę i przyciski. „Dalej” jest zawsze skrajnie po prawej, gdy przycisków jest więcej niż jeden.
        /// Gdy go nie ma, po prawej stoi główny przycisk planszy, czyli pierwszy w danych sceny.
        /// </summary>
        /// <param name="labels">Napisy przycisków w kolejności z danych sceny.</param>
        /// <param name="actions">Co robią kolejne przyciski.</param>
        public static Transform Add(Transform parent, ButtonPointer pointer, string board, IReadOnlyList<string> labels, IReadOnlyList<Action> actions)
        {
            Transform root = new GameObject("Plansza").transform;
            root.SetParent(parent, false);
            Pictures.AddPanel(root, "plansza/" + board, 1);
            var row = new List<PanelButton>();
            foreach (int index in OrderFromLeft(labels))
            {
                row.Add(pointer.Add(new PanelButton(root, "przycisk/" + FileOf(labels[index]), actions[index])));
            }
            float left = GapM * (row.Count - 1) / -2;
            row.ForEach(button => left -= button.Size.x / 2);
            float y = -Pictures.SizeOf("plansza/" + board).y / 2 - GapM - row[0].Size.y / 2;
            foreach (PanelButton button in row)
            {
                button.Root.localPosition = new Vector3(left + button.Size.x / 2, y, -0.01f);
                left += button.Size.x + GapM;
            }
            pointer.IsChoosing = true;
            return root;
        }

        /// <summary>Kolejność przycisków od lewej do prawej. „Dalej”, a gdy go nie ma, główny przycisk, stoi na końcu, czyli po prawej.</summary>
        public static List<int> OrderFromLeft(IReadOnlyList<string> labels)
        {
            int main = 0;
            var order = new List<int>();
            for (int i = 0; i < labels.Count; i++)
            {
                main = labels[i] == "Dalej" ? i : main;
                order.Add(i);
            }
            order.Remove(main);
            order.Add(main);
            return order;
        }

        private static string FileOf(string label) => label switch
        {
            "Dalej" => "dalej",
            "Jeszcze raz" => "jeszcze_raz",
            "Zakończ" => "zakoncz",
            _ => throw new ArgumentException("Brakuje obrazka przycisku: " + label),
        };
    }
}
