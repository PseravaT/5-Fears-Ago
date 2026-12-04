using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu de pausa (Esc ou Start do controle). NÃO vai na pasta Editor.
/// Use Tools > Menu > Criar Menu de Pausa (Esc) para montar tudo na cena.
///
/// Pausa o jogo (Time.timeScale = 0), mostra o cursor e oferece: continuar, resolução, tela, volume,
/// salvar, reiniciar a cena, voltar ao menu principal e sair.
/// </summary>
public class MenuDePausa : MonoBehaviour
{
    /// <summary>True enquanto o jogo está pausado. Outros scripts (câmera, personagem) podem checar isto.</summary>
    public static bool Pausado { get; private set; }

    private static int frameDeFechamento = -1;
    public static bool BloqueiaInteracao => Pausado || Time.frameCount == frameDeFechamento;

    /// <summary>Outros scripts podem ligar isto para impedir a pausa (ex.: durante uma cutscene ou um puzzle que usa Esc).</summary>
    public static bool Bloqueado;

    [Header("Interface")]
    [Tooltip("Objeto com todo o visual da pausa (começa escondido)")]
    [SerializeField] private GameObject painel;
    [SerializeField] private Button botaoContinuar;
    [SerializeField] private Button botaoSalvar;
    [SerializeField] private Button botaoReiniciar;
    [SerializeField] private Button botaoMenu;
    [SerializeField] private Button botaoSair;
    [Tooltip("Texto pequeno para avisos, ex.: 'Jogo salvo.'")]
    [SerializeField] private TMP_Text textoStatus;
    [Tooltip("Item selecionado ao abrir (para teclado/controle)")]
    [SerializeField] private Selectable primeiroItem;

    [Header("Cenas")]
    [SerializeField] private string cenaMenu = "Menu";

    [Header("Comportamento")]
    [Tooltip("Pausa também o áudio (falas, ambiente) enquanto o menu está aberto")]
    [SerializeField] private bool pausarAudio = true;
    [Tooltip("Mostra e destrava o cursor enquanto pausado, e devolve ao estado anterior ao continuar")]
    [SerializeField] private bool controlarCursor = true;

    [Header("Eventos (opcional)")]
    [Tooltip("Ex.: desligar o script de olhar com o mouse")]
    public UnityEvent aoPausar;
    [Tooltip("Ex.: ligar de volta o script de olhar com o mouse")]
    public UnityEvent aoRetomar;

    private float escalaAntes = 1f;
    private bool cursorVisivelAntes;
    private CursorLockMode travaAntes;

    private Coroutine rotinaAviso;
    private bool emOpcoes;
    private Button botaoOpcoes;
    private Selectable[] acoesPausa;
    private Selectable[] controlesOpcoes;
    private GameObject[] linhasOpcoes;
    private TMP_Text[] titulos;
    private TMP_Text rotuloOpcoes;
    private TMP_Text valorFiltros;

    private void AlternarFiltros()
    {
        DamageSystem.DefinirFiltrosVisuais(!DamageSystem.FiltrosVisuaisAtivos);
        AtualizarValorFiltros();
    }

    private void AoNavegarNoFiltro(BaseEventData evento)
    {
        if (!(evento is AxisEventData eixo)) return;
        if (eixo.moveDir != MoveDirection.Left && eixo.moveDir != MoveDirection.Right) return;

        AlternarFiltros();
        eixo.Use();
    }

    private void AtualizarValorFiltros()
    {
        valorFiltros.text = DamageSystem.FiltrosVisuaisAtivos ? "Ligado" : "Desligado";
    }

    private void PrepararOpcoes()
    {
        if (!botaoContinuar || !painel) return;
        Transform lista = botaoContinuar.transform.parent;
        var seletores = lista.GetComponentsInChildren<SeletorDeOpcao>(true);
        var volume = lista.GetComponentInChildren<Slider>(true);
        if (seletores.Length != 2 || !volume) return;

        botaoOpcoes = Instantiate(botaoContinuar, lista);
        botaoOpcoes.name = "Item_Opcoes";
        botaoOpcoes.onClick = new Button.ButtonClickedEvent();
        botaoOpcoes.onClick.AddListener(() => MostrarPagina(!emOpcoes));
        rotuloOpcoes = botaoOpcoes.GetComponentInChildren<TMP_Text>(true);
        titulos = System.Array.FindAll(painel.GetComponentsInChildren<TMP_Text>(true),
            t => string.Equals(t.text, "PAUSA", System.StringComparison.OrdinalIgnoreCase));
        acoesPausa = new Selectable[] { botaoContinuar, botaoOpcoes, botaoSalvar, botaoReiniciar, botaoMenu, botaoSair };
        Button botaoFiltros = Instantiate(botaoContinuar, lista);
        botaoFiltros.name = "Item_FiltrosDeDano";
        botaoFiltros.onClick = new Button.ButtonClickedEvent();
        botaoFiltros.onClick.AddListener(AlternarFiltros);
        var movimento = new EventTrigger.Entry { eventID = EventTriggerType.Move };
        movimento.callback.AddListener(AoNavegarNoFiltro);
        botaoFiltros.gameObject.AddComponent<EventTrigger>().triggers.Add(movimento);
        TMP_Text rotuloFiltros = botaoFiltros.GetComponentInChildren<TMP_Text>(true);
        rotuloFiltros.text = "Filtro de dano";
        rotuloFiltros.characterSpacing = 0f;
        rotuloFiltros.margin = new Vector4(0f, 0f, 24f, 0f);
        rotuloFiltros.enableAutoSizing = true;
        rotuloFiltros.fontSizeMin = 24f;
        rotuloFiltros.fontSizeMax = rotuloOpcoes.fontSize;
        valorFiltros = Instantiate(rotuloFiltros, rotuloFiltros.transform.parent);
        valorFiltros.name = "EstadoDosFiltros";
        RectTransform colunaValor = (RectTransform)seletores[0].transform;
        RectTransform estado = valorFiltros.rectTransform;
        estado.anchorMin = colunaValor.anchorMin;
        estado.anchorMax = colunaValor.anchorMax;
        estado.pivot = colunaValor.pivot;
        estado.sizeDelta = colunaValor.sizeDelta;
        estado.anchoredPosition = colunaValor.anchoredPosition;
        TMP_Text valorTela = seletores[1].TextoValor;
        if (valorTela != null)
        {
            valorFiltros.color = valorTela.color;
            valorFiltros.colorGradient = valorTela.colorGradient;
            valorFiltros.colorGradientPreset = valorTela.colorGradientPreset;
            valorFiltros.enableVertexGradient = valorTela.enableVertexGradient;
        }
        valorFiltros.margin = Vector4.zero;
        valorFiltros.alignment = TextAlignmentOptions.Center;
        valorFiltros.fontSizeMax = 45f;
        valorFiltros.raycastTarget = false;

        controlesOpcoes = new Selectable[] { seletores[0], seletores[1], volume, botaoFiltros, botaoOpcoes };
        linhasOpcoes = new GameObject[controlesOpcoes.Length - 1];
        for (int i = 0; i < linhasOpcoes.Length; i++)
        {
            Transform linha = controlesOpcoes[i].transform;
            while (linha.parent != lista) linha = linha.parent;
            linhasOpcoes[i] = linha.gameObject;
        }
        MostrarPagina(false);
    }

    private void MostrarPagina(bool opcoes)
    {
        if (!botaoOpcoes) return;
        emOpcoes = opcoes;
        if (opcoes) AtualizarValorFiltros();
        foreach (var acao in acoesPausa)
            if (acao && acao != botaoOpcoes) acao.gameObject.SetActive(!opcoes);
        foreach (var linha in linhasOpcoes) linha.SetActive(opcoes);
        foreach (var titulo in titulos) titulo.text = opcoes ? "OP\u00c7\u00d5ES" : "PAUSA";
        if (rotuloOpcoes) rotuloOpcoes.text = opcoes ? "Voltar" : "Op\u00e7\u00f5es";
        if (textoStatus) textoStatus.gameObject.SetActive(!opcoes);

        if (opcoes) botaoOpcoes.transform.SetAsLastSibling();
        else botaoOpcoes.transform.SetSiblingIndex(botaoContinuar.transform.GetSiblingIndex() + 1);

        Selectable anterior = null;
        foreach (var atual in opcoes ? controlesOpcoes : acoesPausa)
        {
            if (!atual) continue;
            var nav = atual.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = anterior;
            nav.selectOnDown = null;
            atual.navigation = nav;
            if (anterior)
            {
                var volta = anterior.navigation;
                volta.selectOnDown = atual;
                anterior.navigation = volta;
            }
            anterior = atual;
        }
        if (painel.activeInHierarchy)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)botaoOpcoes.transform.parent);
            (opcoes ? controlesOpcoes[0] : botaoOpcoes).Select();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Resetar()
    {
        Pausado = false;
        Bloqueado = false;
        frameDeFechamento = -1;
    }

    void Awake()
    {
        Pausado = false;
        GarantirEventSystem();
        if (painel != null) painel.SetActive(false);
        if (textoStatus != null) textoStatus.text = "";

        PrepararOpcoes();
        if (botaoContinuar) botaoContinuar.onClick.AddListener(Retomar);
        if (botaoSalvar) botaoSalvar.onClick.AddListener(Salvar);
        if (botaoReiniciar) botaoReiniciar.onClick.AddListener(Reiniciar);
        if (botaoMenu) botaoMenu.onClick.AddListener(IrParaOMenu);
        if (botaoSair) botaoSair.onClick.AddListener(SairDoJogo);
    }

    void Update()
    {
        // E confirma o item selecionado (igual ao Enter) enquanto a pausa está aberta
        if (Pausado) ConfirmarComTecla.Verificar();

        bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool start = Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
        if (!esc && !start) return;

        if (Pausado && emOpcoes) MostrarPagina(false);
        else if (Pausado) Retomar();
        else Pausar();
    }

    void OnDestroy()
    {
        // Se a cena sumir com o jogo pausado, devolve o tempo e o áudio ao normal
        if (!Pausado) return;

        Pausado = false;
        Time.timeScale = escalaAntes;
        AudioListener.pause = false;
    }

    /// <summary>A UI só responde se a cena tiver um EventSystem. Se faltar, cria um com o módulo do Input System.</summary>
    private static void GarantirEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;

        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        Debug.Log("[MenuDePausa] A cena não tinha EventSystem; criei um automaticamente.", go);
    }

    /// <summary>
    /// A inspeção usa Esc para sair. Enquanto ela está aberta, ou acabou de fechar neste mesmo frame,
    /// a pausa não abre (isso também vale para o botão Start do controle).
    /// </summary>
    private static bool InspecaoTemPrioridade()
    {
        GerenciadorDeInspecao inspecao = GerenciadorDeInspecao.Instancia;
        if (inspecao != null && (inspecao.EstaInspecionando || inspecao.FechouNesteFrame)) return true;

        if (PuzzleIngredientes.Instancia != null &&
            (PuzzleIngredientes.Instancia.EstaAtivo || PuzzleIngredientes.Instancia.FechouNesteFrame))
            return true;

        if (ControleCameraInteracao.BloqueiaPausa) return true;

        // Inventário aberto: o Esc não faz nada, só o I fecha
        return GerenciadorDeInventario.InventarioAberto;
    }

    // ---------- PAUSAR / RETOMAR ----------

    public void Pausar()
    {
        if (Pausado || Bloqueado || InspecaoTemPrioridade()) return;
        Pausado = true;

        escalaAntes = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        if (pausarAudio) AudioListener.pause = true;

        if (controlarCursor)
        {
            cursorVisivelAntes = Cursor.visible;
            travaAntes = Cursor.lockState;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        if (emOpcoes) MostrarPagina(false);
        if (painel != null) painel.SetActive(true);
        if (textoStatus != null) textoStatus.text = "";
        SelecionarPrimeiro();

        aoPausar?.Invoke();
    }

    public void Retomar()
    {
        if (!Pausado) return;

        RestaurarEstado();
        aoRetomar?.Invoke();
    }

    /// <summary>Volta tempo, áudio, cursor e esconde o painel. Usado ao continuar e antes de trocar de cena.</summary>
    private void RestaurarEstado()
    {
        frameDeFechamento = Time.frameCount;
        Pausado = false;
        Time.timeScale = escalaAntes;
        AudioListener.pause = false;

        if (controlarCursor)
        {
            Cursor.visible = cursorVisivelAntes;
            Cursor.lockState = travaAntes;
        }

        if (painel != null) painel.SetActive(false);
    }

    private void SelecionarPrimeiro()
    {
        if (EventSystem.current == null) return;

        Selectable alvo = primeiroItem != null ? primeiroItem : botaoContinuar;
        if (alvo != null) EventSystem.current.SetSelectedGameObject(alvo.gameObject);
    }

    // ---------- AÇÕES ----------

    private void Salvar()
    {
        // Puzzles e inventário já são salvos na hora; aqui gravamos também a cena atual para o "Continuar"
        EstadoDoJogo.SalvarCena(SceneManager.GetActiveScene().name);
        PlayerPrefs.Save();
        MostrarAviso("Jogo salvo (slot " + EstadoDoJogo.SlotAtual + ").");
    }

    private void Reiniciar()
    {
        string cena = SceneManager.GetActiveScene().name;
        RestaurarEstado();
        SceneManager.LoadScene(cena);
    }

    private void IrParaOMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded(cenaMenu))
        {
            MostrarAviso("Cena do menu não está no Build.");
            Debug.LogError($"[MenuDePausa] A cena '{cenaMenu}' não está nas Build Settings.", this);
            return;
        }

        RestaurarEstado();

        // O menu principal precisa do cursor livre
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        SceneManager.LoadScene(cenaMenu);
    }

    private void SairDoJogo()
    {
        RestaurarEstado();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- AVISO ----------

    private void MostrarAviso(string mensagem)
    {
        if (textoStatus == null) return;

        if (rotinaAviso != null) StopCoroutine(rotinaAviso);
        rotinaAviso = StartCoroutine(AvisoRotina(mensagem));
    }

    private System.Collections.IEnumerator AvisoRotina(string mensagem)
    {
        textoStatus.text = mensagem;
        yield return new WaitForSecondsRealtime(2f);
        textoStatus.text = "";
        rotinaAviso = null;
    }
}