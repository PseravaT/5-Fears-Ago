using UnityEngine;
using UnityEngine.UI;
using TMPro;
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

    [Header("Nome do Item acima do Dot")]
    [Tooltip("Exibe o 'Display Name' configurado no componente Interagivel acima do dot.")]
    [SerializeField] private bool mostrarNomeDoItem = true;
    [Tooltip("Se marcado, o nome só aparece quando o jogador entra na área de interação (dot expandido).")]
    [SerializeField] private bool mostrarNomeApenasQuandoPerto = true;
    [Tooltip("Se marcado, oculta o texto quando o Display Name ainda estiver no padrão 'interaja' ou vazio.")]
    [SerializeField] private bool ocultarSeDisplayNamePadrao = true;
    [Tooltip("Distância em pixels acima da borda superior do dot.")]
    [SerializeField] private float deslocamentoNomeY = 12f;
    [SerializeField] private float tamanhoFonteNome = 16f;
    [SerializeField] private TMP_FontAsset fonteDoNome;
    [SerializeField] private Color corDoNome = Color.white;

    [Header("Contorno e Sombra do Nome (Leitura)")]
    [SerializeField] private bool adicionarContornoESombra = true;
    [SerializeField, Range(0f, 0.5f)] private float espessuraContorno = 0.25f;
    [SerializeField] private Color corContorno = Color.black;
    [SerializeField] private Vector2 deslocamentoSombra = new Vector2(1f, -1f);
    [SerializeField] private Color corSombra = new Color(0f, 0f, 0f, 0.9f);

    private List<Interagivel> allInteractables = new List<Interagivel>();
    private Dictionary<Interagivel, RectTransform> dotInstances = new Dictionary<Interagivel, RectTransform>();
    private Dictionary<Interagivel, Image> dotImages = new Dictionary<Interagivel, Image>();
    private Dictionary<Interagivel, TextMeshProUGUI> dotLabels = new Dictionary<Interagivel, TextMeshProUGUI>();
    private Material materialDoNome;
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

            AtualizarNomeDoItem(interactable, estaDentro, newSize);
        }
    }

    private void AtualizarNomeDoItem(Interagivel interactable, bool estaDentro, float tamanhoDot)
    {
        if (!dotLabels.TryGetValue(interactable, out TextMeshProUGUI label) || label == null) return;

        string nome = interactable.DisplayName;
        bool nomeValido = !string.IsNullOrWhiteSpace(nome) &&
                          (!ocultarSeDisplayNamePadrao || !string.Equals(nome.Trim(), "interaja", System.StringComparison.OrdinalIgnoreCase));

        bool mostrar = mostrarNomeDoItem && nomeValido && (!mostrarNomeApenasQuandoPerto || estaDentro);
        if (label.gameObject.activeSelf != mostrar)
            label.gameObject.SetActive(mostrar);

        if (mostrar)
        {
            if (label.text != nome)
                label.text = nome;

            label.rectTransform.anchoredPosition = new Vector2(0f, (tamanhoDot * 0.5f) + deslocamentoNomeY);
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

        TextMeshProUGUI label = newDot.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null)
        {
            GameObject goLabel = new GameObject("NomeItem", typeof(RectTransform), typeof(TextMeshProUGUI));
            goLabel.transform.SetParent(dotRT, false);
            label = goLabel.GetComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.fontSize = tamanhoFonteNome;
            label.color = corDoNome;
            if (fonteDoNome != null) label.font = fonteDoNome;

            RectTransform lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0.5f, 0.5f);
            lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.sizeDelta = new Vector2(220f, 30f);
        }

        label.gameObject.SetActive(false);
        AplicarEstiloNoNome(label);
        dotLabels.Add(interactable, label);
    }

    private void AplicarEstiloNoNome(TextMeshProUGUI label)
    {
        if (!adicionarContornoESombra || label == null || label.fontSharedMaterial == null) return;

        if (materialDoNome == null)
        {
            materialDoNome = new Material(label.fontSharedMaterial);
            materialDoNome.EnableKeyword("OUTLINE_ON");
            materialDoNome.SetFloat(ShaderUtilities.ID_OutlineWidth, espessuraContorno);
            materialDoNome.SetColor(ShaderUtilities.ID_OutlineColor, corContorno);

            materialDoNome.EnableKeyword("UNDERLAY_ON");
            materialDoNome.SetColor(ShaderUtilities.ID_UnderlayColor, corSombra);
            materialDoNome.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, deslocamentoSombra.x);
            materialDoNome.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, deslocamentoSombra.y);
            materialDoNome.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.25f);
            materialDoNome.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.1f);
        }

        label.fontSharedMaterial = materialDoNome;
    }

    void OnDestroy()
    {
        if (materialDoNome != null)
        {
            Destroy(materialDoNome);
            materialDoNome = null;
        }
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