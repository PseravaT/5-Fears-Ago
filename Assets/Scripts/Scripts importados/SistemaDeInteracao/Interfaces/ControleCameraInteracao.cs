using UnityEngine;
using UnityEngine.Events; // Necessário para os eventos visuais
using UnityEngine.InputSystem;

public class ControleCameraInteracao : MonoBehaviour
{
    [Header("Câmera do Objeto")]
    [SerializeField] private GameObject cameraDesteObjeto;
    [Tooltip("Se marcado, esconde os Renderers do jogador enquanto estiver nesta câmera para ele não tampar a visão.")]
    [SerializeField] private bool ocultarJogadorNaVisao = true;

    [Header("O que acontece ao ENTRAR?")]
    public UnityEvent aoEntrarNaVisao;

    [Header("O que acontece ao SAIR?")]
    public UnityEvent aoSairDaVisao;

    private static int visoesAtivas = 0;
    private static int ultimoFrameFechado = -1;

    /// <summary>true enquanto alguma câmera de interação estiver aberta ou acabou de fechar neste frame.</summary>
    public static bool BloqueiaPausa => visoesAtivas > 0 || ultimoFrameFechado == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetarEstaticos()
    {
        visoesAtivas = 0;
        ultimoFrameFechado = -1;
    }

    private bool estaInteragindo = false;
    private readonly System.Collections.Generic.List<Renderer> renderersOcultadosDoJogador = new System.Collections.Generic.List<Renderer>();

    public void EntrarNaVisao()
    {
        if (estaInteragindo) return;

        var puzzle = GetComponent<PuzzleIngredientes>();
        if (puzzle != null && puzzle.JaConcluido) return;

        estaInteragindo = true;
        visoesAtivas++;

        if (ocultarJogadorNaVisao)
            OcultarJogador();

        if (cameraDesteObjeto != null)
            cameraDesteObjeto.SetActive(true);

        PuzzleIngredientes puzzleNesteObjeto = GetComponent<PuzzleIngredientes>();

        if (puzzleNesteObjeto != null)
        {
            // Se este objeto tem um PuzzleIngredientes, espera o diálogo terminar para abrir o puzzle
            // (sem sair da visão da câmera ainda!)
            puzzleNesteObjeto.EsperarDialogoEIniciarPuzzle();
        }
        else if (GerenciadorDeDialogo.Instancia != null)
        {
            // Objeto comum sem puzzle: sai da visão da câmera quando o diálogo fechar
            GerenciadorDeDialogo.Instancia.aoFecharDialogo.RemoveListener(SairDaVisao);
            GerenciadorDeDialogo.Instancia.aoFecharDialogo.AddListener(SairDaVisao);
        }
        
        // Dispara tudo que você configurar no Inspector para desligar
        aoEntrarNaVisao?.Invoke(); 
    }

    void Update()
    {
        if (estaInteragindo && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SairDaVisao();
        }
    }

    public void SairDaVisao()
    {
        if (!estaInteragindo) return;

        estaInteragindo = false;
        if (visoesAtivas > 0) visoesAtivas--;
        ultimoFrameFechado = Time.frameCount;

        // Se tinha um puzzle esperando o diálogo ou aberto neste objeto, cancela/fecha junto com a saída
        if (TryGetComponent<PuzzleIngredientes>(out var puzzle))
        {
            puzzle.CancelarEsperaDeDialogo();
            if (puzzle.EstaAtivo)
            {
                puzzle.FecharPuzzle(cancelado: true);
            }
        }

        if (GerenciadorDeDialogo.Instancia != null)
        {
            GerenciadorDeDialogo.Instancia.aoFecharDialogo.RemoveListener(SairDaVisao);

            // Se saiu apertando ESC enquanto o diálogo ainda estava aberto, esconde o diálogo também
            if (GerenciadorDeDialogo.Instancia.DialogoEstaAtivo)
            {
                GerenciadorDeDialogo.Instancia.EsconderTexto();
            }
        }

        if (cameraDesteObjeto != null)
            cameraDesteObjeto.SetActive(false);

        RestaurarJogador();

        // Dispara tudo que você configurar no Inspector para religar
        aoSairDaVisao?.Invoke();
    }

    void OnDisable()
    {
        if (estaInteragindo)
        {
            estaInteragindo = false;
            if (visoesAtivas > 0) visoesAtivas--;
        }

        RestaurarJogador();

        if (GerenciadorDeDialogo.Instancia != null)
        {
            GerenciadorDeDialogo.Instancia.aoFecharDialogo.RemoveListener(SairDaVisao);
        }
    }

    private void OcultarJogador()
    {
        renderersOcultadosDoJogador.Clear();

        walking jogador = FindAnyObjectByType<walking>();
        if (jogador == null) return;

        foreach (Renderer r in jogador.GetComponentsInChildren<Renderer>(false))
        {
            if (r != null && r.enabled)
            {
                r.enabled = false;
                renderersOcultadosDoJogador.Add(r);
            }
        }
    }

    private void RestaurarJogador()
    {
        for (int i = 0; i < renderersOcultadosDoJogador.Count; i++)
        {
            if (renderersOcultadosDoJogador[i] != null)
                renderersOcultadosDoJogador[i].enabled = true;
        }
        renderersOcultadosDoJogador.Clear();
    }
}