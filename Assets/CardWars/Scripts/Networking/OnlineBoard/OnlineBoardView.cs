using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardWars.OnlineBoard
{
    // Canonical data is authored once; perspective only changes visual labels and colors.
    public sealed class OnlineBoardView : MonoBehaviour
    {
        [Serializable]
        private struct Lane
        {
            public int id;
            public int terrain; // Legacy serialized values: Land=1, Highground=2, Aquatic=3.
            public Transform[] slots; // Seat One 1/2, then Seat Two 1/2.
            public Transform[] attacks; // Indexed by attacking seat.
        }

        [SerializeField] private Camera boardCamera;
        [SerializeField] private Transform[] portals;
        [SerializeField] private Lane[] lanes;
        private BoardSeat viewer;
        private GUIStyle markerStyle;

        public static bool IsAlly(BoardSeat viewer, BoardSeat owner) => viewer != BoardSeat.None && viewer == owner;

        public bool Configure(BoardSeat seat)
        {
            if (seat != BoardSeat.One && seat != BoardSeat.Two) return false;
            if (!boardCamera || portals == null || portals.Length != 2 || !portals[0] || !portals[1] ||
                portals[0] == portals[1] || lanes == null || lanes.Length != 8) return false;
            var anchors = new HashSet<Transform>();
            for (int i = 0; i < lanes.Length; ++i)
            {
                var lane = lanes[i];
                if (lane.id != i + 1 || lane.terrain != (i < 2 ? 2 : i < 6 ? 1 : 3) ||
                    lane.slots == null || lane.slots.Length != 4 || lane.attacks == null || lane.attacks.Length != 2) return false;
                foreach (var slot in lane.slots)
                    if (!slot || slot.gameObject.scene != gameObject.scene || !anchors.Add(slot)) return false;
                for (int j = 0; j < 2; j++)
                    if (!lane.attacks[j] || !anchors.Add(lane.attacks[j]) || !lane.attacks[j].IsChildOf(portals[1 - j])) return false;
            }
            viewer = seat;
            return true;
        }

        private void OnGUI()
        {
            if (viewer == BoardSeat.None || !boardCamera) return;
            if (markerStyle == null)
                markerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            DrawPortalLegend(BoardSeat.One, 8);
            DrawPortalLegend(BoardSeat.Two, 29);
            for (int i = 0; i < lanes.Length; i++)
            {
                DrawLabel(lanes[i].slots[0], BoardSeat.One, $"L{i + 1}.1");
                DrawLabel(lanes[i].slots[2], BoardSeat.Two, $"L{i + 1}.1");
            }
        }

        private void DrawLabel(Transform anchor, BoardSeat owner, string label)
        {
            Vector3 p = boardCamera.WorldToScreenPoint(anchor.position);
            if (p.z <= 0 || p.x < 0 || p.x > Screen.width || p.y < 0 || p.y > Screen.height) return;
            var rect = new Rect(Mathf.Clamp(p.x - 20f, 0, Screen.width - 40f),
                Mathf.Clamp(Screen.height - p.y - 9f, 0, Screen.height - 18f), 40f, 18f);
            Color before = GUI.contentColor;
            GUI.contentColor = Color.black;
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), label, markerStyle);
            GUI.contentColor = SeatColor(owner);
            GUI.Label(rect, label, markerStyle);
            GUI.contentColor = before;
        }

        private void DrawPortalLegend(BoardSeat owner, float y)
        {
            Color before = GUI.contentColor;
            GUI.contentColor = SeatColor(owner);
            GUI.Box(new Rect(Screen.width - 134, y, 126, 20),
                $"{(IsAlly(viewer, owner) ? "ALLY" : "ENEMY")} {owner} PORTAL");
            GUI.contentColor = before;
        }

        private Color SeatColor(BoardSeat owner) => IsAlly(viewer, owner)
            ? new Color(0.52f, 1f, 0.72f) : new Color(1f, 0.59f, 0.51f);
    }
}
