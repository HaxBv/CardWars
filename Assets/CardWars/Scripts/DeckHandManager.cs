
using Sirenix.OdinInspector;
using CardWars.Match;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DeckHandManager : MonoBehaviour
{

    public static DeckHandManager Instance;
    [Header("DECK")]
    public CardDataBase DataBase;
    public GameObject CardPrefab;

    [Header("HAND")]
    public RectTransform CardsInHand;
    public int InitialCards = 4;
    public int MaxHandSize = 8;

    [Header("LAYOUT")]
    public float CardSpacing = 20f;

    [SerializeField] private List<CardInstance> deck = new();
    [Header("HAND ANIMATION")]
    [SerializeField] private float HideDistance = 350f;
    [SerializeField] private float AnimationDuration = 0.4f;

    private Vector2 originalHandPosition;
    private Coroutine handAnimation;



    [Header("OBJECT POOL")]
    [SerializeField] private Transform CardPool;

    private Stack<GameObject> pooledCards = new Stack<GameObject>();


    [Header("CARD PHASE RESTRICTIONS")]
    [SerializeField] private PhasesSystem phasesSystem;

    [Header("OPTIONAL: READ-ONLY HAND PROTOTYPE")]
    [SerializeField] private LocalHandPrototype handPrototype;
    private bool prototypeMode;
    public bool IsReadOnlyPrototype => prototypeMode;
    public static bool BlocksLegacyInput => Instance != null && Instance.IsReadOnlyPrototype;
    private readonly List<GameObject> projectedCards = new();


    [Header("CARD DRAG EFFECT")]
    [SerializeField, Range(0f, 300f)]
    private float OtherCardsLowerDistance = 100f;

    [SerializeField, Min(0.01f)]
    private float OtherCardsAnimationDuration = 0.25f;

    private Dictionary<RectTransform, Coroutine> cardAnimations = new();

    private void Awake()
    {
        prototypeMode = handPrototype != null;
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }
    private void Start()
    {
        originalHandPosition = CardsInHand.anchoredPosition;
        if (IsReadOnlyPrototype)
        {
            handPrototype.Initialize(this);
            return;
        }

        if (phasesSystem == null)
            phasesSystem = FindFirstObjectByType<PhasesSystem>();

        CreateDeck();

        for (int i = 0; i < InitialCards; i++)
            DrawCard();

        RefreshCardAvailability();
    }
    private void OnEnable()
    {
        if (IsReadOnlyPrototype)
            return;
        PhasesSystem.OnTimeOfDayEnded += DrawCard;
        PhasesSystem.OnPhaseChanged += OnPhaseChanged;
        PhasesSystem.OnFaseCombateIniciada += HideHand;
        PhasesSystem.OnTimeOfDayStarted += ShowHand;

        SelectionManager.OnSelectionStateChanged +=
    HandleSelectionStateChanged;
        BattleResolver.OnQueueBusyChanged += HandleQueueBusyChanged;
    }

    private void OnDisable()
    {
        PhasesSystem.OnTimeOfDayEnded -= DrawCard;

        PhasesSystem.OnPhaseChanged -= OnPhaseChanged;
        PhasesSystem.OnFaseCombateIniciada -= HideHand;
        PhasesSystem.OnTimeOfDayStarted -= ShowHand;
        SelectionManager.OnSelectionStateChanged -=
    HandleSelectionStateChanged;
        BattleResolver.OnQueueBusyChanged -= HandleQueueBusyChanged;
    }
    private void HandleSelectionStateChanged(bool isSelecting)
    {
        RefreshCardAvailability();
    }
    private void HandleQueueBusyChanged(bool isBusy)
    {
        RefreshCardAvailability();
    }
    private void OnPhaseChanged(TurnPhase phase)
    {
        RefreshCardAvailability();
    }

    private bool CanDragCard(CardInstance card)
    {
        if (IsReadOnlyPrototype || card == null ||
            PhasesSystem.Instance == null)
            return false;
        if (PhasesSystem.Instance.IsTransitioning)
            return false;
        // Bloqueo durante la resolución de eventos.
        if (BattleResolver.Instance != null &&
            BattleResolver.Instance.IsQueueBusy)
        {
            return false;
        }

        // Bloqueo durante la selección de objetivos.
        if (SelectionManager.Instance != null &&
            SelectionManager.Instance.IsSelecting)
        {
            return false;
        }

        CardType type = card.CardData.Type;

        switch (PhasesSystem.Instance.CurrentPhase)
        {
            case TurnPhase.TroopTurn:
                return type == CardType.Troop;

            case TurnPhase.SpellAndDomainTurn:
                return type == CardType.Spell ||
                       type == CardType.Domain;

            case TurnPhase.CombatTurn:
                return false;
        }

        return false;
    }

    public void RefreshCardAvailability()
    {
        foreach (Transform child in CardsInHand)
        {
            if (!child.gameObject.activeSelf)
                continue;

            CardDisplay display =
                child.GetComponentInChildren<CardDisplay>(true);

            CardDrag drag =
                child.GetComponentInChildren<CardDrag>(true);

            if (display == null)
                continue;

            bool canDrag = CanDragCard(display.CardInstance);

            // Permitir o bloquear el arrastre.
            if (drag != null)
                drag.SetDraggable(canDrag);

            // Oscurecer la carta modificando sus colores.
            CardVisualDimmer dimmer =
                child.GetComponent<CardVisualDimmer>();

            if (dimmer != null)
                dimmer.SetDarkened(!canDrag);

            // CanvasGroup de toda la carta.
            CanvasGroup group = child.GetComponent<CanvasGroup>();

            if (group == null)
                group = child.gameObject.AddComponent<CanvasGroup>();

            // Transparencia únicamente durante el arrastre.
            group.alpha = 1f;
            // Mantener los clics habilitados.
            group.blocksRaycasts = true;
        }
    }

    public void SetCardDragState(CardDisplay selectedCard, bool isDragging)
    {
        if (IsReadOnlyPrototype)
            return;
        foreach (Transform child in CardsInHand)
        {
            if (!child.gameObject.activeSelf)
                continue;

            RectTransform rect = child as RectTransform;
            CardDisplay display = child.GetComponentInChildren<CardDisplay>(true);

            if (rect == null || display == null)
                continue;

            // Durante el arrastre, la carta seleccionada permanece arriba.
            if (isDragging && display == selectedCard)
            {
                StopCardAnimation(rect);

                rect.anchoredPosition = new Vector2(
                    rect.anchoredPosition.x,
                    0f
                );

                continue;
            }

            // Las demás bajan; al soltar, todas regresan.
            float targetY = isDragging ? -OtherCardsLowerDistance : 0f;

            AnimateCard(rect, targetY);
        }
    }
    private void StopCardAnimation(RectTransform rect)
    {
        if (rect == null)
            return;

        if (cardAnimations.TryGetValue(rect, out Coroutine animation))
        {
            if (animation != null)
                StopCoroutine(animation);

            cardAnimations.Remove(rect);
        }
    }
    private void AnimateCard(RectTransform card, float targetY)
    {
        // Detener cualquier animación anterior de esta carta.
        StopCardAnimation(card);

        // Iniciar la nueva animación.
        cardAnimations[card] =
            StartCoroutine(MoveCard(card, targetY));
    }

    private IEnumerator MoveCard(RectTransform card, float targetY)
    {
        float startY = card.anchoredPosition.y;
        float elapsed = 0f;

        float duration = Mathf.Max(
            0.01f,
            OtherCardsAnimationDuration
        );

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);

            // Animar solamente Y y conservar la X actual.
            card.anchoredPosition = new Vector2(
                card.anchoredPosition.x,
                Mathf.Lerp(startY, targetY, smooth)
            );

            yield return null;
        }

        card.anchoredPosition = new Vector2(
            card.anchoredPosition.x,
            targetY
        );

        cardAnimations.Remove(card);
    }




    private void CreateDeck()
    {
        deck.Clear();

        if (DataBase == null || DataBase.TroopCardByID == null)
            return;

        foreach (TroopCardData card in DataBase.TroopCardByID.Values)
        {
            if (card == null)
                continue;

            int copies = card.MaxDeckCopies;

            if (copies <= 0)
                continue;

            for (int i = 0; i < copies; i++)
            {
                CardInstance instance =
                    CardInstanceFactory.Create(card);

                deck.Add(instance);
            }
        }

        // Barajar el mazo.
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);

            (deck[i], deck[randomIndex]) =
                (deck[randomIndex], deck[i]);
        }

        Debug.Log($"Mazo generado con {deck.Count} cartas.");
    }



    public void DrawCard()
    {
        if (IsReadOnlyPrototype || deck.Count == 0)
            return;

        if (GetHandCount() >= MaxHandSize)
            return;

        CardInstance card = deck[deck.Count - 1];

        deck.RemoveAt(deck.Count - 1);

        AddCardToHand(card);
    }

    [Button]
    public void SpecificCard(TroopCardData card)
    {
        if (IsReadOnlyPrototype || deck.Count == 0)
            return;

        if (GetHandCount() >= MaxHandSize)
            return;
        if (card == null)
            return;


        CardInstance instance = CardInstanceFactory.Create(card);
        AddCardToHand(instance);
    }


    // Para cartas devueltas por Bounce.
    // No aplica el límite de la mano.
    public void ReturnCardToPool(GameObject card)
    {
        if (IsReadOnlyPrototype || card == null)
            return;

        // Buscar el objeto principal de la carta en CardsInHand.
        Transform cardRoot = card.transform;

        while (cardRoot.parent != null &&
               cardRoot.parent != CardsInHand)
        {
            cardRoot = cardRoot.parent;
        }

        if (cardRoot.parent != CardsInHand)
        {
            Debug.LogWarning("La carta no pertenece a CardsInHand.");
            return;
        }

        RecycleCard(cardRoot.gameObject);
        RefreshHand();
    }

    private void RecycleCard(GameObject rootObject)
    {
        RectTransform rect = rootObject.GetComponent<RectTransform>();

        if (rect != null)
        {
            StopCardAnimation(rect);

            rect.anchoredPosition = new Vector2(
                rect.anchoredPosition.x,
                0f
            );
        }
        CardDisplay display = rootObject.GetComponentInChildren<CardDisplay>(true);

        if (display != null)
            display.ClearCard();

        rootObject.SetActive(false);
        rootObject.transform.SetParent(CardPool, false);

        pooledCards.Push(rootObject);
    }

    internal void RenderPrototypeHand(MatchHandView view)
    {
        if (!IsReadOnlyPrototype)
            return;

        foreach (var root in projectedCards)
            RecycleCard(root);
        projectedCards.Clear();

        foreach (var card in view.Hand)
        {
            if (DataBase.CardsByID.TryGetValue(card.GlobalCardId, out var asset) && asset != null)
                projectedCards.Add(AddCardToHand(CardInstanceFactory.Create(asset), card.InstanceId));
        }
        RefreshHand();
        RefreshCardAvailability();
    }

    private GameObject AddCardToHand(CardInstance card, string projectedInstanceId = null)
    {
        GameObject newCard;

        // Obtener una carta del pool o crear una nueva.
        if (pooledCards.Count > 0)
        {
            newCard = pooledCards.Pop();
            newCard.transform.SetParent(CardsInHand, false);
        }
        else
        {
            newCard = Instantiate(CardPrefab, CardsInHand);
        }

        // Cancelar animaciones anteriores y restaurar posición.
        RectTransform newRect = newCard.GetComponent<RectTransform>();

        if (newRect != null)
        {
            StopCardAnimation(newRect);

            newRect.anchoredPosition = new Vector2(
                newRect.anchoredPosition.x,
                0f
            );
        }

        CardDisplay display =
            newCard.GetComponentInChildren<CardDisplay>(true);

        CardVisualDimmer dimmer =
            newCard.GetComponent<CardVisualDimmer>();

        // Restaurar los colores originales.
        if (dimmer != null)
            dimmer.SetDarkened(false);

        if (display != null)
        {
            if (projectedInstanceId == null)
                display.SetCard(card);
            else
                display.BindPrototypeCard(card, projectedInstanceId);
        }

        // Guardar los colores actuales de la nueva carta.
        if (dimmer != null)
            dimmer.CacheOriginalColors();

        CanvasGroup group = newCard.GetComponent<CanvasGroup>();

        if (group != null)
        {
            group.alpha = 1f;
            group.blocksRaycasts = true;
        }

        newCard.SetActive(true);

        if (projectedInstanceId == null)
        {
            RefreshHand();
            RefreshCardAvailability();
        }
        return newCard;
    }


    public int GetHandCount()
    {
        int count = 0;

        foreach (Transform child in CardsInHand)
        {
            if (child.gameObject.activeSelf)
                count++;
        }

        return count;
    }

    public void RefreshHand()
    {
        List<RectTransform> cards = new List<RectTransform>();

        foreach (Transform child in CardsInHand)
        {
            if (!child.gameObject.activeSelf)
                continue;

            if (child.TryGetComponent(out RectTransform rect))
                cards.Add(rect);
        }

        int count = cards.Count;

        if (count == 0)
            return;

        float cardWidth = cards[0].rect.width;
        float containerWidth = CardsInHand.rect.width;

        float step = cardWidth + CardSpacing;

        // Reducir separación si las cartas no caben.
        if (count > 1)
        {
            float availableStep =
                (containerWidth - cardWidth) / (count - 1);

            step = Mathf.Min(step, Mathf.Max(0f, availableStep));
        }

        // Distribución centrada.
        float startX = -(count - 1) * step / 2f;

        for (int i = 0; i < count; i++)
        {
            cards[i].anchoredPosition = new Vector2(
            startX + i * step,
            cards[i].anchoredPosition.y);

        }
    }

    public void HideHand()
    {
        AnimateHand(originalHandPosition + Vector2.down * HideDistance);
    }

    public void ShowHand()
    {
        AnimateHand(originalHandPosition);
    }

    private void AnimateHand(Vector2 targetPosition)
    {
        if (handAnimation != null)
            StopCoroutine(handAnimation);

        handAnimation = StartCoroutine(MoveHand(targetPosition));
    }

    private IEnumerator MoveHand(Vector2 targetPosition)
    {
        Vector2 startPosition = CardsInHand.anchoredPosition;

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, AnimationDuration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);

            CardsInHand.anchoredPosition = Vector2.Lerp(
                startPosition,
                targetPosition,
                smooth
            );

            yield return null;
        }

        CardsInHand.anchoredPosition = targetPosition;
        handAnimation = null;
    }

}
