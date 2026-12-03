using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class PuzzleIngredientes : MonoBehaviour
{
    public enum TipoOpcao
    {
        Ingrediente1,
        Ingrediente2,
        Ingrediente3,
        Ingrediente4,
        Ingrediente5
    }

    [System.Serializable]
    public class PoteOpcao
    {
        [Tooltip("Nome mostrado no texto do pote selecionado (opcional).")]
        public string nomeExibicao;
        [Tooltip("Qual ingrediente este pote representa na sequência.")]
        public TipoOpcao tipo;
        [Tooltip("Transform do pote na cena 3D (o marcador vai para a posição dele).")]
        public Transform pote;
    }

    [Header("Painel Principal do Puzzle")]
    [SerializeField] private GameObject painelPuzzle;
    [SerializeField] private TextMeshProUGUI textoInstrucao;
    [Tooltip("Opcional: ícone/objeto de UI 'ESC para sair' exibido enquanto o puzzle está ativo.")]
    [SerializeField] private GameObject dicaEscParaSair;
    [Tooltip("Opcional: ícone/objeto de UI de seleção exibido enquanto o puzzle está ativo.")]
    [SerializeField] private GameObject dicaSelecao;

    [Header("Potes ao redor do caldeirão")]
    [Tooltip("Coloque na ordem em que o marcador deve passar (A/D percorre a lista em círculo).")]
    [SerializeField] private List<PoteOpcao> potes = new List<PoteOpcao>();

    [Header("Marcador de seleção")]
    [Tooltip("Objeto 3D que fica em cima do pote selecionado. Precisa estar numa layer que a câmera do puzzle renderiza.")]
    [SerializeField] private Transform marcador;
    [Tooltip("Deslocamento do marcador em relação ao centro do pote, em espaço de mundo.")]
    [SerializeField] private Vector3 deslocamentoDoMarcador = new Vector3(0f, 0.3f, 0f);
    [Tooltip("Texto opcional com o nome do pote selecionado. Pode ser TMP de UI (fica fixo na tela) ou TextMeshPro 3D (fica em cima do pote, virado para a câmera).")]
    [SerializeField] private TMP_Text textoNomeDoPote;
    [Tooltip("Só vale para o texto 3D: deslocamento em relação ao pote, em espaço de mundo.")]
    [SerializeField] private Vector3 deslocamentoDoNome = new Vector3(0f, 0.5f, 0f);
    [Tooltip("Objeto da câmera que mostra o puzzle (ex.: Camera Ponche). O texto 3D vira para ela. Se vazio, usa a Camera.main.")]
    [SerializeField] private Transform cameraDoPuzzle;

    [Header("Persistência")]
    [SerializeField] private string idUnico = "caldeirao"; // único para cada puzzle

    [Header("Sequência Correta dos 5 Ingredientes")]
    [SerializeField] private TipoOpcao[] sequenciaCorreta = new TipoOpcao[]
    {
        TipoOpcao.Ingrediente1,
        TipoOpcao.Ingrediente2,
        TipoOpcao.Ingrediente3,
        TipoOpcao.Ingrediente4,
        TipoOpcao.Ingrediente5
    };

    [Header("Mensagens de Texto no Topo")]
    [TextArea(2, 3)]
    [SerializeField] private string mensagemInicial = "Qual o primeiro ingrediente que devo colocar?";
    [TextArea(2, 3)]
    [SerializeField] private string[] mensagensAcerto = new string[]
    {
        "Certo, o primeiro já foi! Qual devo colocar depois?",
        "Muito bem, segundo ingrediente adicionado. O que vem a seguir?",
        "Mais um! Estamos quase lá... qual é o próximo?",
        "Quase pronto! Falta apenas o último ingrediente..."
    };
    [TextArea(2, 3)]
    [SerializeField] private string mensagemErro = "Droga... ingrediente errado! Vamos voltar ao início... qual deve ser a ordem?";
    [TextArea(2, 3)]
    [SerializeField] private string mensagemConclusao = "Perfeito! A mistura está pronta!";

    [Header("Efeitos Sonoros Opcionais")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip somNavegacao;
    [SerializeField] private AudioClip somErro;
    [SerializeField] private AudioClip somConclusao;

    [Header("Sons de Acerto (vários, sorteados a cada acerto)")]
    [Tooltip("Arraste aqui os clipes (ex.: splash_01 ... splash_10). Um é sorteado a cada acerto, sem repetir o anterior.")]
    [SerializeField] private AudioClip[] sonsAcerto;
    [Tooltip("AudioSource exclusivo dos acertos (opcional). Se vazio, um é criado automaticamente. É separado para o pitch não afetar os outros sons.")]
    [SerializeField] private AudioSource audioSourceAcerto;
    [Tooltip("Pitch sorteado entre mínimo e máximo. Abaixo de 1 = mais grave.")]
    [SerializeField, Range(0.1f, 1.5f)] private float pitchAcertoMin = 0.70f;
    [SerializeField, Range(0.1f, 1.5f)] private float pitchAcertoMax = 0.85f;
    [Tooltip("Corta o som depois de X segundos (0 = toca o clipe inteiro).")]
    [SerializeField, Min(0f)] private float duracaoMaximaAcerto = 0.6f;
    [Tooltip("Tempo do fade-out no final do corte, para não estalar.")]
    [SerializeField, Min(0f)] private float fadeOutAcerto = 0.08f;
    [SerializeField, Range(0f, 1f)] private float volumeAcerto = 1f;

    [Header("Eventos")]
    public UnityEvent aoIniciarPuzzle;
    public UnityEvent aoCancelarPuzzle;
    public UnityEvent aoConcluirPuzzle;

    // Estado interno
    private int indiceSelecionado = 0;
    private int passoAtualSequencia = 0;
    private bool puzzleAtivo = false;
    private int frameAtivacao = -1;
    private int ultimoFrameFechado = -1;
    private bool puzzleConcluido = false;
    private bool concluindo = false;
    private int ultimoSomAcertoIndice = -1;
    private Coroutine rotinaCorteAcerto;
    public bool JaConcluido => puzzleConcluido;

    public static PuzzleIngredientes Instancia;

    public bool EstaAtivo => puzzleAtivo;
    public bool FechouNesteFrame => Time.frameCount == ultimoFrameFechado;

    void Awake()
    {
        if (EstadoDoJogo.PuzzleConcluido(idUnico))
        {
            puzzleConcluido = true;
            if (TryGetComponent<Interagivel>(out var interagivel))
                interagivel.SetEnabled(false);
        }
        Instancia = this;

        PrepararAudioSourceAcerto();

        if (painelPuzzle != null)
            painelPuzzle.SetActive(false);

        if (dicaEscParaSair != null)
            dicaEscParaSair.SetActive(false);

        if (dicaSelecao != null)
            dicaSelecao.SetActive(false);

        if (marcador != null)
            marcador.gameObject.SetActive(false);

        if (textoNomeDoPote is TextMeshPro)
            textoNomeDoPote.gameObject.SetActive(false);
    }

    /// <summary>
    /// Garante um AudioSource próprio para os acertos (o pitch é do AudioSource inteiro,
    /// então não pode ser o mesmo usado pelos outros sons).
    /// </summary>
    private void PrepararAudioSourceAcerto()
    {
        if (audioSourceAcerto == null)
        {
            audioSourceAcerto = gameObject.AddComponent<AudioSource>();
            audioSourceAcerto.playOnAwake = false;
            audioSourceAcerto.loop = false;

            // Herda as configurações do AudioSource principal, se existir
            if (audioSource != null)
            {
                audioSourceAcerto.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
                audioSourceAcerto.spatialBlend = audioSource.spatialBlend;
                audioSourceAcerto.minDistance = audioSource.minDistance;
                audioSourceAcerto.maxDistance = audioSource.maxDistance;
            }
        }
    }

    /// <summary>
    /// Chame este método no AoEntrarNaVisao (junto com o MostrarTexto do diálogo).
    /// Ele espera APENAS este diálogo terminar para abrir o puzzle, e depois se desconecta
    /// para que outros diálogos da cena não abram o puzzle!
    /// </summary>
    public void EsperarDialogoEIniciarPuzzle()
    {
        if (puzzleConcluido) return;
        if (GerenciadorDeDialogo.Instancia != null)
        {
            GerenciadorDeDialogo.Instancia.aoFecharDialogo.RemoveListener(AoTerminarDialogoDoCaldeirao);
            GerenciadorDeDialogo.Instancia.aoFecharDialogo.AddListener(AoTerminarDialogoDoCaldeirao);
        }
        else
        {
            if (puzzleConcluido) return;
            IniciarPuzzle();
        }
    }

    private void AoTerminarDialogoDoCaldeirao()
    {
        CancelarEsperaDeDialogo();
        IniciarPuzzle();
    }

    public void CancelarEsperaDeDialogo()
    {
        if (GerenciadorDeDialogo.Instancia != null)
        {
            GerenciadorDeDialogo.Instancia.aoFecharDialogo.RemoveListener(AoTerminarDialogoDoCaldeirao);
        }
    }

    /// <summary>
    /// Inicia o puzzle imediatamente.
    /// </summary>
    public void IniciarPuzzle()
    {
        // Se ainda houver algum balão de diálogo aberto, fecha para não sobrepor
        if (GerenciadorDeDialogo.Instancia != null && GerenciadorDeDialogo.Instancia.DialogoEstaAtivo)
        {
            GerenciadorDeDialogo.Instancia.EsconderTexto();
        }

        if (painelPuzzle != null)
            painelPuzzle.SetActive(true);

        if (dicaEscParaSair != null)
            dicaEscParaSair.SetActive(true);

        if (dicaSelecao != null)
            dicaSelecao.SetActive(true);

        puzzleAtivo = true;
        concluindo = false;
        frameAtivacao = Time.frameCount;
        passoAtualSequencia = 0;
        indiceSelecionado = 0;

        AtualizarMensagemTopo(mensagemInicial);
        AtualizarSelecaoVisual();

        aoIniciarPuzzle?.Invoke();
    }

    void Update()
    {
        if (!puzzleAtivo) return;

        // Evita ler o input no mesmo frame exato em que o puzzle abriu com a tecla E
        if (Time.frameCount <= frameAtivacao) return;

        ProcessarNavegacao();
        ProcessarConfirmacaoECancelamento();
    }

    private void ProcessarNavegacao()
    {
        if (potes == null || potes.Count == 0 || concluindo) return;

        var teclado = Keyboard.current;
        if (teclado == null) return;

        int total = potes.Count;
        int passo = 0;

        // A / seta esquerda = pote anterior | D / seta direita = próximo pote (em círculo)
        if (teclado.aKey.wasPressedThisFrame || teclado.leftArrowKey.wasPressedThisFrame) passo = -1;
        else if (teclado.dKey.wasPressedThisFrame || teclado.rightArrowKey.wasPressedThisFrame) passo = 1;

        if (passo == 0) return;

        indiceSelecionado = (indiceSelecionado + passo + total) % total;
        TocarSom(somNavegacao);
        AtualizarSelecaoVisual();
    }

    private void ProcessarConfirmacaoECancelamento()
    {
        if (Keyboard.current == null || concluindo) return;

        // Tecla ESC: Cancelar e sair a qualquer momento
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            FecharPuzzle(cancelado: true);
            return;
        }

        // Tecla E: Confirmar opção destacada
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            ConfirmarOpcaoSelecionada();
        }
    }

    private void ConfirmarOpcaoSelecionada()
    {
        if (indiceSelecionado < 0 || indiceSelecionado >= potes.Count) return;

        PoteOpcao slot = potes[indiceSelecionado];

        // Verifica acerto ou erro com base na sequência esperada
        if (passoAtualSequencia < sequenciaCorreta.Length && slot.tipo == sequenciaCorreta[passoAtualSequencia])
        {
            // --- ACERTOU O PASSO ---
            passoAtualSequencia++;

            if (passoAtualSequencia >= sequenciaCorreta.Length)
            {
                // Concluiu todos os ingredientes!
                concluindo = true;
                TocarSom(somConclusao);
                AtualizarMensagemTopo(mensagemConclusao);
                StartCoroutine(RotinaConclusao());
            }
            else
            {
                TocarSomAcerto();
                string textoFeedback = (passoAtualSequencia - 1 < mensagensAcerto.Length)
                    ? mensagensAcerto[passoAtualSequencia - 1]
                    : "Correto! Qual o próximo ingrediente?";
                AtualizarMensagemTopo(textoFeedback);
            }
        }
        else
        {
            // --- ERROU A SEQUÊNCIA ---
            passoAtualSequencia = 0; // Volta à estaca zero
            TocarSom(somErro);
            AtualizarMensagemTopo(mensagemErro);

            // Penalização: aciona dano / estágio no sistema de vida global
            if (SistemaDeVida.Instancia != null)
            {
                SistemaDeVida.Instancia.RegistrarErroPuzzle();
            }
            else
            {
                SistemaDeVida.RegistrarErroGlobal();
            }
        }
    }

    private IEnumerator RotinaConclusao()
    {
        yield return new WaitForSeconds(1.2f);

        puzzleConcluido = true;
        EstadoDoJogo.MarcarPuzzleConcluido(idUnico);

        if (TryGetComponent<Interagivel>(out var interagivel))
            interagivel.SetEnabled(false);

        FecharPuzzle(cancelado: false);
        aoConcluirPuzzle?.Invoke();
    }

    public void FecharPuzzle(bool cancelado)
    {
        puzzleAtivo = false;
        ultimoFrameFechado = Time.frameCount;

        if (GerenciadorDeDialogo.Instancia != null)
        {
            GerenciadorDeDialogo.Instancia.aoFecharDialogo.RemoveListener(AoTerminarDialogoDoCaldeirao);
        }

        if (painelPuzzle != null)
            painelPuzzle.SetActive(false);

        if (dicaEscParaSair != null)
            dicaEscParaSair.SetActive(false);

        if (dicaSelecao != null)
            dicaSelecao.SetActive(false);

        if (marcador != null)
            marcador.gameObject.SetActive(false);

        if (textoNomeDoPote is TextMeshPro)
            textoNomeDoPote.gameObject.SetActive(false);

        // Se este objeto também tiver ControleCameraInteracao, sai da visão da câmera ao fechar/concluir o puzzle
        if (TryGetComponent<ControleCameraInteracao>(out var cameraInteracao))
        {
            cameraInteracao.SairDaVisao();
        }

        if (cancelado)
        {
            aoCancelarPuzzle?.Invoke();
        }
    }

    private void AtualizarMensagemTopo(string mensagem)
    {
        if (textoInstrucao != null)
            textoInstrucao.text = mensagem;
    }

    private void AtualizarSelecaoVisual()
    {
        if (potes == null || potes.Count == 0) return;
        if (indiceSelecionado < 0 || indiceSelecionado >= potes.Count) return;

        PoteOpcao atual = potes[indiceSelecionado];

        if (marcador != null && atual.pote != null)
        {
            if (!marcador.gameObject.activeSelf) marcador.gameObject.SetActive(true);
            marcador.position = atual.pote.position + deslocamentoDoMarcador;
        }

        if (textoNomeDoPote != null)
        {
            textoNomeDoPote.text = atual.nomeExibicao;

            // Texto 3D: liga e coloca em cima do pote selecionado
            if (textoNomeDoPote is TextMeshPro && atual.pote != null)
            {
                if (!textoNomeDoPote.gameObject.activeSelf) textoNomeDoPote.gameObject.SetActive(true);
                textoNomeDoPote.transform.position = atual.pote.position + deslocamentoDoNome;
            }
        }
    }

    // Texto 3D sempre de frente para a câmera (acompanha a câmera mesmo durante transições)
    void LateUpdate()
    {
        if (!puzzleAtivo || !(textoNomeDoPote is TextMeshPro)) return;

        Transform c = cameraDoPuzzle != null
            ? cameraDoPuzzle
            : (Camera.main != null ? Camera.main.transform : null);
        if (c == null) return;

        textoNomeDoPote.transform.rotation = c.rotation;
    }

    private void TocarSom(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    // ------------------------------------------------------------------
    //  SOM DE ACERTO: sorteia um clipe, abaixa o pitch e corta o final
    // ------------------------------------------------------------------
    private void TocarSomAcerto()
    {
        if (sonsAcerto == null || sonsAcerto.Length == 0) return;

        PrepararAudioSourceAcerto();

        // Sorteia um clipe diferente do último (quando há mais de um)
        // Obs.: UnityEngine.Random explícito, pois "using System;" deixa "Random" ambíguo.
        int indice = UnityEngine.Random.Range(0, sonsAcerto.Length);
        if (sonsAcerto.Length > 1)
        {
            int tentativas = 0;
            while ((indice == ultimoSomAcertoIndice || sonsAcerto[indice] == null) && tentativas < 10)
            {
                indice = UnityEngine.Random.Range(0, sonsAcerto.Length);
                tentativas++;
            }
        }

        AudioClip clip = sonsAcerto[indice];
        if (clip == null) return;
        ultimoSomAcertoIndice = indice;

        // Interrompe o corte do acerto anterior, se ainda estiver rodando
        if (rotinaCorteAcerto != null)
        {
            StopCoroutine(rotinaCorteAcerto);
            rotinaCorteAcerto = null;
        }

        float pitchMin = Mathf.Min(pitchAcertoMin, pitchAcertoMax);
        float pitchMax = Mathf.Max(pitchAcertoMin, pitchAcertoMax);

        audioSourceAcerto.Stop();
        audioSourceAcerto.clip = clip;
        audioSourceAcerto.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
        audioSourceAcerto.volume = volumeAcerto;
        audioSourceAcerto.Play();

        if (duracaoMaximaAcerto > 0f)
            rotinaCorteAcerto = StartCoroutine(RotinaCortarAcerto());
    }

    private IEnumerator RotinaCortarAcerto()
    {
        // Tempo de espera até começar o fade-out
        float esperar = Mathf.Max(0f, duracaoMaximaAcerto - fadeOutAcerto);
        yield return new WaitForSecondsRealtime(esperar);

        // Fade-out rápido para o corte não estalar
        if (fadeOutAcerto > 0f)
        {
            float t = 0f;
            float volumeInicial = audioSourceAcerto.volume;
            while (t < fadeOutAcerto)
            {
                t += Time.unscaledDeltaTime;
                audioSourceAcerto.volume = Mathf.Lerp(volumeInicial, 0f, t / fadeOutAcerto);
                yield return null;
            }
        }

        audioSourceAcerto.Stop();
        audioSourceAcerto.volume = volumeAcerto;
        rotinaCorteAcerto = null;
    }
}