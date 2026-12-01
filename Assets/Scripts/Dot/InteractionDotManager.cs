using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class InteractionDotManager : MonoBehaviour
{
    [Header("Referências")]
    [Tooltip("Arraste o Prefab da sua Interrogação (UI) aqui")]
    [SerializeField] private GameObject dotPrefab;
    [Tooltip("Arraste a RawImage que renderiza o jogo (Filtro PS1) aqui. NÃO arraste o Canvas!")]
    [SerializeField] private RectTransform uiContainer; 
    [Tooltip("Arraste o TestPlayer aqui")]
    [SerializeField] private Transform player;

    [Header("Configurações de Distância")]
    [SerializeField] private float showDotRadius = 8f; // Distância para o ponto APARECER na tela
    [SerializeField] private float expandDotRadius = 1.5f; // Distância para o ponto EXPANDIR

    [Header("Escala do Dot (UI)")]
    [SerializeField] private float normalSize = 40f; // Tamanho normal (maior para a interrogação)
    [SerializeField] private float expandedSize = 80f; // Tamanho expandido
    [SerializeField] private float scaleSpeed = 12f;

    [Header("Ícone ao Expandir (Opcional)")]
    [Tooltip("Sprite exibido quando o jogador entra na área de interação (ex.: tecla E). Se vazio, mantém a bolinha padrão.")]
    [SerializeField] private Sprite spriteAoExpandir;
    [Tooltip("Cor do ícone quando expandido (padrão branco para não tingir o sprite de verde).")]
    [SerializeField] private Color corAoExpandir = Color.white;

    private List<Interagivel> allInteractables = new List<Interagivel>();
    private Dictionary<Interagivel, RectTransform> dotInstances = new Dictionary<Interagivel, RectTransform>();
    private Dictionary<Interagivel, Image> dotImages = new Dictionary<Interagivel, Image>();
    private Sprite spritePadrao;
    private Color corPadrao = Color.white;
    private PlayerInteractor playerInteractor;

    void Start()
    {
        if (player != null)
            playerInteractor = player.GetComponent<PlayerInteractor>();

        // Busca todos os objetos interagíveis na cena (incluindo os que começam desativados/bloqueados por puzzle)
        allInteractables.AddRange(Object.FindObjectsByType<Interagivel>(FindObjectsInactive.Include));

        foreach (var interactable in allInteractables)
        {
            CreateDotForInteractable(interactable);
        }

        if (JogadorMorreu())
            AlternarDots(false);
    }

    void OnEnable()
    {
        if (JogadorMorreu())
            AlternarDots(false);
    }

    void Update()
    {
        if (JogadorMorreu())
        {
            AlternarDots(false);
            return;
        }

        Camera currentCam = Camera.main; 
        
        // Trava de segurança para evitar erros caso falte alguma referência
        if (currentCam == null || player == null || uiContainer == null) return;

        foreach (var pair in dotInstances)
        {
            Interagivel interactable = pair.Key;
            RectTransform dotTransform = pair.Value;

            // Objeto destruído ou desativado (ex: item coletado): esconde só a bolinha DELE
            if (interactable == null || !interactable.gameObject.activeInHierarchy)
            {
                if (dotTransform != null) dotTransform.gameObject.SetActive(false);
                continue;
            }

            // Se o objeto não puder mais ser interagido (ex: já pegou a chave), esconde
            if (!interactable.CanInteract())
            {
                dotTransform.gameObject.SetActive(false);
                continue;
            }

            // 1. Calcula a distância real em 3D entre o jogador e o objeto
            float distanceToPlayer = Vector3.Distance(player.position, interactable.transform.position);

            // 2. Se estiver muito longe, esconde a interrogação e pula para o próximo
            if (distanceToPlayer > showDotRadius)
            {
                dotTransform.gameObject.SetActive(false);
                continue;
            }

            // 3. Converte a posição 3D para a Porcentagem da Tela (Viewport)
            Vector3 viewportPoint = currentCam.WorldToViewportPoint(interactable.transform.position);

            // Se o Z for menor ou igual a zero, o objeto está nas costas do jogador (esconde)
            if (viewportPoint.z <= 0f)
            {
                dotTransform.gameObject.SetActive(false);
                continue;
            }

            // Passou por todas as verificações (está perto e na frente da câmera), então mostra!
            dotTransform.gameObject.SetActive(true);

            // 4. A MÁGICA DA RAWIMAGE: 
            // Multiplica a porcentagem pelo tamanho real da RawImage e subtrai a metade para centralizar perfeitamente
            Vector2 canvasPos = new Vector2(
                (viewportPoint.x * uiContainer.rect.width) - (uiContainer.rect.width * 0.5f),
                (viewportPoint.y * uiContainer.rect.height) - (uiContainer.rect.height * 0.5f)
            );

            // Move a interrogação para o lugar exato calculado
            dotTransform.anchoredPosition = canvasPos;

            // 5. Lógica de animação de tamanho (escala)
            float targetSize = normalSize;
            bool estaDentro = playerInteractor != null
                ? playerInteractor.EstaDentroDaCaixa(interactable)
                : (distanceToPlayer <= expandDotRadius);

            if (estaDentro)
            {
                targetSize = expandedSize;
            }

            if (dotImages.TryGetValue(interactable, out Image dotImg) && dotImg != null)
            {
                bool usarExpandido = estaDentro && spriteAoExpandir != null;
                Sprite spriteDesejado = usarExpandido ? spriteAoExpandir : spritePadrao;
                Color corDesejada = usarExpandido ? corAoExpandir : corPadrao;

                if (dotImg.sprite != spriteDesejado)
                    dotImg.sprite = spriteDesejado;
                if (dotImg.color != corDesejada)
                    dotImg.color = corDesejada;
            }

            // Faz a transição suave do tamanho atual para o novo tamanho
            float currentSize = dotTransform.sizeDelta.x;
            float newSize = Mathf.Lerp(currentSize, targetSize, scaleSpeed * Time.deltaTime);
            dotTransform.sizeDelta = new Vector2(newSize, newSize);
        }
    }

    void CreateDotForInteractable(Interagivel interactable)
    {
        // Instancia a interrogação como FILHA da RawImage
        GameObject newDot = Instantiate(dotPrefab, uiContainer);
        RectTransform dotRT = newDot.GetComponent<RectTransform>();
        
        dotRT.sizeDelta = new Vector2(normalSize, normalSize);
        
        // Garante que as âncoras e o pivô da interrogação sejam exatamente o centro
        dotRT.anchorMin = new Vector2(0.5f, 0.5f);
        dotRT.anchorMax = new Vector2(0.5f, 0.5f);
        dotRT.pivot = new Vector2(0.5f, 0.5f); 

        Image dotImg = newDot.GetComponent<Image>();
        if (dotImg != null)
        {
            if (spritePadrao == null) spritePadrao = dotImg.sprite;
            if (dotImages.Count == 0) corPadrao = dotImg.color;
            dotImg.preserveAspect = true;
            dotImages.Add(interactable, dotImg);
        }

        dotInstances.Add(interactable, dotRT);
    }

    private static bool JogadorMorreu()
    {
        if (SistemaDeVida.Instancia != null && SistemaDeVida.Instancia.EstaMorto)
            return true;
        if (DamageSystem.Instancia != null && DamageSystem.Instancia.IsDead)
            return true;
        return false;
    }

    // Função para ligar/desligar todo o sistema via UnityEvents
    // (afeta TODAS as bolinhas do cenário: não use para esconder só um item)
    public void AlternarDots(bool mostrar)
    {
        this.enabled = mostrar; 
        
        foreach (var dot in dotInstances.Values)
        {
            if (dot != null) dot.gameObject.SetActive(mostrar);
        }
    }
}