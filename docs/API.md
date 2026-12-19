# Astéria Engine @VERSION@ • Referência C#

## Primeiro componente
Abra + Script C# no Projeto ou + Novo no inspetor. Um arquivo pode expor uma classe pública concreta derivada de Asteria.Behaviour, com construtor público sem parâmetros. Cada vínculo cria uma instância por objeto. Arquivos são compilados separadamente. Use os eventos da cena para comunicar componentes.

    using Asteria;

    public class Plataforma : Behaviour
    {
        public int Passo = 2;

        public override void Update(float dt)
        {
            if (Input.Held("Direita")) Move(Passo, 0);
        }
    }

Este exemplo move por quadro. Para uma velocidade em pixels por segundo use o exemplo de corpo cinemático na seção Física. Compilar verifica a sintaxe e o contrato da classe. Aplicar atualiza a fonte na memória. Salve o projeto com Ctrl+S na janela principal. F5 pede autorização para executar. O código pode acessar a conta local, arquivos e rede. Revise scripts próprios, importados e de prefabs antes de permitir.

## Ciclo de vida
Start() é chamado depois de os componentes iniciais serem criados. Update(float dt) recebe segundos por quadro. O passo normal é limitado a 0,05 s. FixedUpdate(float step) roda na frequência de integração de 120 Hz. Pode executar várias vezes por quadro. Ligue forças contínuas ao passo fixo e leia Pressed no Update.

Depois do Update, avançam as animações e a integração. Posições são resolvidas por varredura. Contatos são enviados antes da retirada dos objetos pendentes. A fila de eventos é processada depois dos contatos. A câmera acompanha o alvo ao fim do quadro.

Stop() executa na retirada do objeto, troca de cena ou encerramento do teste. O programa deve liberar seus próprios recursos. Uma instância cancelada antes de entrar na cena não recebe Start nem Stop.

## Inspetor e objetos
Self é o Item proprietário. Player é o primeiro objeto com o componente de controle principal e pode ser nulo. Find("Nome") devolve o primeiro objeto ativo com esse nome ou nulo. Se houver nomes repetidos, use o Id do item ou o remetente do evento para diferenciar.

Self.X e Self.Y são o centro do sprite em pixels inteiros. O eixo X cresce para a direita e o eixo Y para baixo. Self.Largura, Self.Altura, Self.Grau e Self.Camada alteram aparência e ordem. Move(int dx, int dy) soma deslocamentos. Mudanças durante o teste ficam na simulação.

Campos públicos de instância int, float, double, bool e string podem ser ajustados em Campos. Use ponto decimal para valores fracionários. Os valores da instância substituem os padrões da classe antes de Start. O inspetor preserva os valores quando um componente é desativado.

## Entrada
Input.Held("Pular") indica uma ação mantida. Input.Pressed e Input.Released informam as bordas durante um quadro. Input.HeldSeconds mede a duração. Input.Has testa se o nome existe. Input.Axis("Esquerda", "Direita") devolve -1, 0 ou 1 e anula direções opostas.

Input.Pointer é a posição do mouse no mundo, em PointF. Input.PointerInside indica que o cursor está na área do jogo. Input.Wheel mede o deslocamento da roda no quadro. As ações Principal e Secundária permitem associar botões de mouse ou teclado.

    if (Input.PointerInside && Input.Pressed("Principal"))
        Move((int)Input.Pointer.X - Self.X, (int)Input.Pointer.Y - Self.Y);

Key(System.Windows.Forms.Keys.Space) e Input.Key aceitam uma tecla direta. Para controles reconfiguráveis prefira nomes definidos no menu Jogo.

## Física
Self.Body aponta para RigidBody2D. Mode pode ser BodyMode.Manual, Kinematic ou Dynamic. Manual usa deslocamentos diretos. Cinemático integra velocidade. Dinâmico adiciona massa, arrasto, gravidade e força. Velocidade é dada em px/s. O valor 100 corresponde a uma unidade de massa e a 100% de gravidade.

    public override void Start()
    {
        Self.Collidable = true;
        Self.Body.Mode = BodyMode.Kinematic;
    }

    public override void Update(float dt)
    {
        Self.Body.VelocityX = 180 * Input.Axis("Esquerda", "Direita");
        Self.Body.VelocityY = 180 * Input.Axis("Cima", "Baixo");
    }

Para saltar com um corpo dinâmico, use Self.Body.Grounded e aplique Self.Body.Impulse(0, -500). AddForce acumula força para o passo seguinte. HitWall indica contato lateral. Bounce varia de 0 a 100. IgnoreTiles ignora blocos sólidos. ClampCollider contém os limites do colisor dentro da cena.

## Colisores e gatilhos
Self.Collidable habilita contatos. Self.IsTrigger escolhe um gatilho sem bloqueio. ColliderWidth e ColliderHeight iguais a zero usam o tamanho do sprite. OffsetX e OffsetY movem o centro do colisor. Self.Body.Shape aceita ColliderKind.Box ou ColliderKind.Circle. Caixas são alinhadas aos eixos. Círculos usam o menor eixo.

Self.Body.Group vai de 0 a 15 e Mask define grupos aceitos por bits. Para aceitar apenas os grupos 1 e 3 use (1 << 1) | (1 << 3). Os dois objetos devem aceitar o grupo oposto.

    public override void OnCollisionEnter(Contact2D hit)
    {
        if (hit.IsTile) Log(hit.Map + " " + hit.CellX + "," + hit.CellY);
        else if (hit.IsBoundary) Log("Borda");
        else if (hit.Other != null) Log(hit.Other.Nome);
    }

OnCollisionStay e OnCollisionExit usam a mesma assinatura. NormalX e NormalY apontam para fora do contato. Para gatilhos use OnTriggerEnter(Item other), OnTriggerStay e OnTriggerExit. Um cruzamento rápido pode gerar entrada mesmo que termine fora do gatilho.

## Cena e câmera
SceneName, SceneWidth e SceneHeight descrevem a cena atual. LoadScene("Porto") devolve true se o nome existe e nenhuma troca foi agendada. A troca ocorre ao terminar a atualização. Os componentes da nova cena exigem confiança. Contadores e referências da partida são reiniciados por cena.

    if (Input.Pressed("Interagir") && !LoadScene("Porto"))
        Log("Cena ausente ou troca já pendente.");

Camera.Follow(Self) escolhe o alvo. Camera.Follow(null) mantém a última posição. Camera.Center(400, 220) fixa um centro. Camera.Snap() reposiciona sem transição. Camera.Zoom vai de 1 a 16. Camera.Lag é em segundos, enquanto o painel usa milissegundos. OffsetX e OffsetY deslocam o alvo. DeadZoneX e DeadZoneY configuram as dimensões da zona morta em pixels. Bounds é o recorte de jogo e Limits é a região permitida.

## Animação
Self.PlayAnimation("Corrida") tenta iniciar o clipe e devolve false se ele estiver ausente. O segundo argumento true reinicia o clipe. Self.PauseAnimation() pausa e Self.PauseAnimation(false) retoma. Self.StopAnimation() retorna ao estado de repouso. Self.FrameIndex começa em zero. Self.Animated indica reprodução. Self.FlipX e Self.FlipY espelham a imagem. Self.AnimationSpeed multiplica a passagem do tempo.

    public override void OnAnimationEnd(string clip)
    {
        if (clip == "Explodir") DestroySelf();
    }

A notificação é usada ao finalizar clipes sem repetição. Para pintar blocos sólidos use B no editor. Os eventos de contato com blocos têm IsTile verdadeiro.

## Áudio
PlayAudio(string resource, AudioChannel channel, float volume, bool loop, float pan) encontra o arquivo por nome ou caminho. Os parâmetros após resource são opcionais. O retorno false indica recurso ausente ou ambíguo. O arquivo deve ser WAV PCM mono ou estéreo de 8 ou 16 bits.

    PlayAudio("Sons/Sino.wav");
    PlayAudio("Mar.wav", AudioChannel.Ambience, 0.4f, true, -0.25f);
    StopChannel(AudioChannel.Ambience);

Os canais são Effects, Music, Ambience e Interface. Volume vai de 0 a 1. Panorama vai de -1, à esquerda, a 1, à direita. Músicas substituem a faixa anterior. PlaySound() usa a fonte de áudio do próprio objeto por compatibilidade. O mixer suporta até 32 vozes simultâneas.

## Eventos e metas
Emit("coleta", 1, Self.Nome) envia um evento para a fila da cena. Name é o nome, Value é o inteiro, Text é a mensagem e Sender é o objeto emissor. Componentes ativos ouvem os eventos em ordem. A fila tem limite de 1024 eventos processados por quadro.

    public override void OnEvent(SceneEvent sinal)
    {
        if (sinal.Name == "coleta") Hud.Notify(sinal.Text, 1.2f);
    }

RegisterGoal() declara uma meta para o objeto. CompleteGoal() a marca apenas uma vez. GoalsCompleted() devolve o progresso. AddScore(1) atribui um ponto e Score() consulta a pontuação. Um exemplo de gatilho de uso único deve associar um campo bool da instância à ação.

    private bool coletado;

    public override void OnTriggerEnter(Item outro)
    {
        if (coletado || outro != Player) return;
        coletado = true;
        AddScore(1);
        PlayAudio("Sino.wav");
        CompleteGoal();
        Emit("coleta", 1, Self.Nome);
        DestroySelf();
    }

## Prefabs
Spawn("Modelos/Prisma de luz", 350, 210) retorna uma cópia com Id próprio. Você pode alterar o Item antes da entrada. O motor o inclui no começo do próximo quadro e aplica os componentes e animações. A cena e o modelo em edição ficam preservados.

    var copia = Spawn("Modelos/Prisma de luz", Self.X + 100, Self.Y);
    copia.Nome = "Bônus";
    copia.Grau = 30;

Destroy(copia) cancela uma criação pendente ou solicita remoção de um objeto ativo. DestroySelf() age sobre o dono do script. Prefabs ausentes ou ambíguos geram diagnóstico. Use o caminho completo para nomes duplicados. Há limite de 1024 agendamentos por quadro.

## Placar e depuração
Hud.Caption identifica a fase. Hud.Notify("Mensagem", 2f) mostra um aviso temporário. Hud.ShowScore e Hud.ShowGoals ativam ou escondem os contadores. ScoreLabel e GoalLabel definem o texto. Hud.WinText altera o título da vitória. Hud.AutomaticVictory = false permite controlar o encerramento por código. EndGame("Mensagem") termina a partida.

Log("Mensagem") registra um texto no console. PauseEditor("Verificar contato") pausa no editor ao terminar o quadro. F6 pausa ou retoma. F7 avança um passo. F8 mostra tempo e contatos. F9 abre o console com até 200 registros. F10 inspeciona os objetos e campos básicos. Ctrl+F9 e Ctrl+F10 funcionam também quando F9 ou F10 foram vinculadas a uma ação do jogo.

Depois de encerrar com Esc use Jogo → Exportar medições do último teste. O CSV guarda até 600 amostras de desenho da última cena.


