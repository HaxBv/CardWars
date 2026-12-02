using System;
using System.Collections.Generic;
using CardWars.Match;
using UnityEngine;

// Local-only harness for two human perspectives. It has no gameplay command or phase wiring.
public sealed class LocalHandPrototype : MonoBehaviour
{
    [SerializeField] private string localActorId = "local-human";
    [SerializeField] private string otherActorId = "second-human";
    [SerializeField] private MatchSide localSide = MatchSide.Ally;
    [SerializeField] private int[] localDeckGlobalIds = Array.Empty<int>();
    [SerializeField] private int[] otherDeckGlobalIds = Array.Empty<int>();
    [SerializeField] private uint seed = 1;
    [SerializeField, Min(0)] private int ordinaryHandLimit = 8;

    private MatchCommandHandler match;
    private DeckHandManager presentation;
    private MatchHandView displayed;
    private bool showOther;

    internal void Initialize(DeckHandManager target)
    {
        if (match != null)
            return;
        var assets = target.DataBase != null ? target.DataBase.CardsByID : null;
        if (assets == null)
        {
            Debug.LogError("Hand prototype needs a global card catalog.", this);
            return;
        }

        var supported = new Dictionary<int, MatchCardKind>();
        foreach (var entry in assets)
        {
            switch (entry.Value)
            {
                case TroopCardData troop when troop.Type == CardType.Troop:
                    supported.Add(entry.Key, MatchCardKind.Troop);
                    break;
                case SpellCardData spell when spell.Type == CardType.Spell:
                    supported.Add(entry.Key, MatchCardKind.Spell);
                    break;
                case DomainCardData domain when domain.Type == CardType.Domain:
                    supported.Add(entry.Key, MatchCardKind.Domain);
                    break;
            }
        }

        try
        {
            var state = MatchDecks.Initialize(Guid.NewGuid().ToString("N"), localActorId, localSide,
                localDeckGlobalIds, otherActorId, otherDeckGlobalIds, supported, seed);
            match = new MatchCommandHandler(state, ordinaryHandLimit: ordinaryHandLimit);
            presentation = target;
            Render();
        }
        catch (ArgumentException exception)
        {
            Debug.LogError($"Invalid hand prototype configuration: {exception.Message}", this);
        }
    }

    public void TogglePerspective()
    {
        if (match == null || presentation == null)
            return;
        showOther = !showOther;
        Render();
    }

    public bool EndNextPeriod()
    {
        if (match == null || presentation == null)
            return false;

        var previous = match.State.LastEndedPeriod;
        var next = previous.HasValue && previous.Value.Period == MatchPeriod.Alba
            ? new MatchPeriodId(previous.Value.Round, MatchPeriod.Ocaso)
            : new MatchPeriodId(previous.HasValue ? previous.Value.Round + 1 : 1, MatchPeriod.Alba);
        if (!match.TryEndPeriod(next))
            return false;
        Render();
        return true;
    }

    private void Render()
    {
        // Local harness can inspect either seat. A network endpoint must derive this actor from authentication.
        displayed = match.GetHandView(showOther ? otherActorId : localActorId);
        presentation.RenderPrototypeHand(displayed);
    }

    private void OnGUI()
    {
        if (presentation == null || displayed == null)
            return;
        GUILayout.BeginArea(new Rect(10, 10, 315, 125), GUI.skin.box);
        GUILayout.Label("HAND PROTOTYPE — READ ONLY");
        GUILayout.Label($"{displayed.ActorId} ({displayed.Side}) · Hand {displayed.Hand.Count} · Deck {displayed.DeckCount}");
        GUILayout.Label($"Other hand {displayed.OpponentHandCount} · Other deck {displayed.OpponentDeckCount} · r{displayed.Revision}");
        if (GUILayout.Button("Inspect other human seat"))
            TogglePerspective();
        if (GUILayout.Button("Simulate next period end"))
            EndNextPeriod();
        GUILayout.EndArea();
    }
}
