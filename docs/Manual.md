# Astéria Engine @VERSION@ • Manual do editor

## Salvar, desfazer e recuperar

Abra uma cópia do .ely antigo e prefira **Arquivo → Salvar como** antes de usar as ferramentas novas. Arquivos salvos na @VERSION@ podem perder campos se forem gravados novamente em editores anteriores.

**Ctrl+Z** desfaz uma edição. **Ctrl+Y** ou **Ctrl+Shift+Z** refazem. A digitação em uma caixa de texto tem prioridade até Enter. Os botões de seta mostram se ainda há estados disponíveis. Arrastar, girar ou redimensionar do início ao fim conta como uma edição. Alterar o projeto depois de voltar no histórico descartará o ramo futuro. O limite é de 80 estados, podendo cair antes disso quando a soma dos XMLs ultrapassa 48 MiB ou quando as mídias únicas ultrapassam 192 MiB. Os dois últimos estados têm prioridade. Um recurso reimportado ocupa espaço adicional enquanto ainda for possível desfazer a troca.

**Ctrl+S** grava por arquivo temporário no mesmo diretório. Em sistemas de arquivos que suportam a substituição atômica do Windows, a versão anterior é mantida ao lado com o sufixo .asteria-anterior. Se outro editor tiver gravado o projeto desde a abertura, use **Ctrl+Shift+S** com um novo nome. O editor compara o conteúdo antes de substituir o arquivo. Isso reduz conflitos, sem oferecer edição colaborativa simultânea.

A cada 15 segundos, se houver mudanças confirmadas, uma tarefa local grava o último estado em %LOCALAPPDATA%\Asteria\Recovery. O histórico em memória não é persistido. Há duas gerações de rascunho por documento. Após uma interrupção, escolha **Arquivo → Recuperar rascunho**, confira a data do arquivo e salve a cópia recuperada com um novo nome. A recuperação não executa scripts. **Recuperar versão anterior** abre uma cópia da versão guardada pelo último salvamento. Salvar com sucesso ou fechar normalmente descartando as mudanças limpa os rascunhos da sessão. Não há garantia para a última fração de minuto, arrastos ainda abertos, texto não aplicado na janela C# ou falhas de disco.

## Recursos e prefabs

Em **Projeto**, selecione uma pasta ou crie subpastas. **Recursos → Importar** aceita imagens PNG, BMP, GIF estático, JPEG, áudio WAV PCM e script C#. Filtre miniaturas pelo nome ou pasta no campo Buscar. Arraste uma miniatura ou um arquivo da árvore para a cena. Uma imagem ou prefab cria um objeto na posição de soltura. Um som ou script solto sobre um objeto é associado a ele.

O menu de contexto da árvore oferece **Onde é usado?**, renomeação, exportação de cópia, substituição e remoção. A substituição preserva o identificador interno e os vínculos. Remover arquivos apenas altera o projeto. Uma referência conhecida ou pasta com conteúdo impede a remoção. Buscas por texto dentro do seu próprio código C# não são analisadas. Se usar nomes em Find, revise-os após mudar o nome de objetos.

**Editar → Criar prefab da seleção** armazena um modelo na pasta atual e liga o objeto a ele. O diamante identifica uma instância vinculada. Dê dois cliques no modelo para inserir uma cópia no centro ou arraste-o até a cena. Modificações em instâncias continuam locais até **Aplicar ao prefab**. Esse comando substitui as configurações das demais instâncias em todas as cenas, exceto nome, posição, rotação e camada. **Restaurar do prefab** retoma os valores do modelo com as mesmas exceções. **Desvincular prefab** conserva o objeto sem novos vínculos. O modelo representa um único objeto, com recursos, propriedades e componentes. Não existem prefabs aninhados.

## Câmera, zoom e camadas

Use a roda do mouse na cena para ampliar sob o cursor e arraste com o botão do meio para navegar. **F** enquadra a seleção. **Home** mostra o mundo inteiro. Esses ajustes de visualização não alteram o projeto. O zoom do jogo é outro controle, em **Cena → Câmera do jogo**. Defina o tamanho visível em unidades do mundo, a ampliação entre 100 e 1600%, o ponto central ou o seguimento do personagem. Suavização em milissegundos igual a zero acompanha imediatamente. O ponto central é limitado às bordas. Ative o contorno dourado para prever o enquadramento inicial.

Em **Cena → Camadas e paralaxe**, selecione uma camada, configure nome, opacidade, exibição e bloqueio. Um novo número adiciona uma camada ao aplicar. Marque a opção de mover a seleção se desejar atribuir esse número ao objeto atual. Restaurar remove a configuração, sem excluir os objetos. O bloqueio protege a manipulação sobre a cena. A hierarquia e o inspetor continuam disponíveis. Um objeto oculto ainda pode participar da simulação.

A paralaxe muda somente a posição desenhada durante o jogo. Use 100% para elementos físicos e personagens e teste 20 a 70% em fundos. Em 0%, o deslocamento da câmera não move o elemento. Para evitar bordas expostas nas extremidades, use fundos com margem suficiente.

Em um componente, Camera.Target, Camera.X, Camera.Y, Camera.Width, Camera.Height e Camera.Bounds informam o enquadramento atual. Camera.Zoom usa fator, por exemplo 1.5f. Camera.Lag usa segundos. Camera.Follow(Self) inicia o seguimento. Camera.Snap() elimina o atraso naquele instante. Camera.Center(500, 300) posiciona a câmera e encerra o seguimento. As mudanças feitas durante a simulação não alteram a cena original.

## Configurar o enquadramento

Em **Cena → Câmera do jogo**, escolha câmera fixa, alvo principal automático ou um objeto específico. Uma seleção explícita é guardada pelo identificador do objeto, mesmo se houver vários com o mesmo nome. O botão Usar seleção escolhe o objeto do inspetor. Clicar na visão geral fixa o centro. A prévia inferior exibe apenas o recorte visto pelo jogador. Alterações no diálogo são locais até Aplicar.

A zona morta é o tamanho total da faixa livre, em pixels do mundo. Por exemplo, X=80 permite andar 40 pixels para cada lado antes de a câmera acompanhar. Y=0 acompanha qualquer movimento vertical. A suavidade é o tempo de resposta em milissegundos. Deslocamentos antecipam a visão na direção indicada. As margens recuam o limite do mundo para dentro. Se a área delimitada for menor que a janela, o motor reduz a área visível mantendo a proporção.

A guia pontilhada pode ser ligada pelo menu **Cena → Mostrar enquadramento**. Cor, opacidade e visibilidade ficam gravadas por cena. A visão geral no diálogo mantém a indicação para ajuste mesmo que a guia do editor esteja desligada. Não aparece durante a partida. A API oferece Camera.DeadZoneX, Camera.DeadZoneY, Camera.DeadZone e Camera.Limits.

## Componentes e scripts

A demonstração moderna cria C# editável na pasta Scripts. O seletor Papel foi removido. Em **Componentes…** é possível combinar alvo principal, movimento, áudio e lógica legada de arquivos antigos. Objetos novos começam sem funções fixas. Marque Colisível nos dois objetos se precisar testar contato. Cada script vinculado possui seus próprios campos e pode coexistir com outros na mesma instância. **Jogo → Aplicar scripts da demonstração** reconhece as imagens Veleiro, Cristal, Mina e Ilha, conserva os componentes existentes e guarda os campos legados para compatibilidade. O comando é reversível. Use uma cópia ao migrar.

Cristal.cs configura um gatilho. RegisterGoal() declara uma meta. CompleteGoal() só avança essa meta uma vez. AddScore(1) soma explicitamente um ponto e Score() retorna o valor acumulado. GoalsCompleted() informa o progresso. PlayAudio("Sino.wav") procura o recurso pelo nome, sem fonte fixa. DestroySelf() agenda a remoção para a conclusão da atualização. Os eventos de entrada ocorrem no contato, não em todos os quadros seguintes.

## Animação por quadros

No inspetor escolha **Animação…**. Crie um clipe, informe o nome, selecione uma imagem e use + Imagem. Para folhas, defina quantas colunas e linhas há e adicione a folha inteira. A leitura é da esquerda para a direita, de cima para baixo. Duração atual afeta apenas o quadro selecionado. Duração de todos padroniza o clipe. O tempo é informado em milissegundos. Remova ou reordene os quadros. Marque Repetir, Ida e volta e Iniciar com este clipe conforme o caso. Confira a prévia e aplique. Limite de 4096 quadros por clipe.

Em C# use Self.PlayAnimation("Navegar"), Self.PlayAnimation("Giro", true) para reiniciar, Self.PauseAnimation(), Self.PauseAnimation(false), Self.StopAnimation() e Self.AnimationSpeed. Self.FrameIndex começa em zero. OnAnimationEnd(string clip) é chamado uma vez no término de um clipe que não repete. Self.FlipX e Self.FlipY invertem o desenho durante o teste.

## Pintar cenários

Em **Cena → Pintar mapa de blocos** ou **B**, escolha uma imagem ou folha, defina a grade da folha e clique na célula desejada. Escolha o nome do mapa, o tamanho quadrado em pixels, a camada e se há colisão. Arraste com o botão esquerdo para pintar e com o direito para apagar. Shift preenche ou apaga um retângulo. Ctrl e clique copiam uma célula. R gira o pincel, botão central navega e Esc encerra. Os blocos sólidos aparecem destacados em vermelho no modo de pintura. Uma pincelada gera uma única ação de desfazer. As células são desenhadas antes dos objetos de mesma camada. O máximo é 65.536 células por plano do mapa. Alterar o tamanho da célula reposiciona a malha inteira. Camadas com colisão devem manter paralaxe de 100%.

## Mar e tubarão em camadas

1. Abra uma cópia do seu .ely. Use B e selecione o mapa original. A lista mostra nome, número da camada e tamanho. Confira a camada em que os blocos antigos ficaram gravados.
2. Escolha a camada ativa 0, a imagem do mar e a grade da folha. Clique no recorte desejado. Marque **Bloco sólido** apenas se quiser bloquear movimento. Dê o nome **Mar**, clique em **Salvar pincel** e depois em **Pintar**. Shift e arrasto preenchem um retângulo.
3. Pressione B, mantenha o mesmo mapa e mude **Camada ativa** para 1. Escolha o PNG do tubarão com fundo transparente. Ajuste recorte, rotação e colisão. Salve como **Tubarão** e pinte sobre o mar. A camada 1 fica por cima da 0. Pixels opacos da imagem cobrem o fundo.
4. Para reutilizar, escolha a camada e dê duplo clique no pincel da paleta à direita. Ctrl e clique copiam apenas da camada ativa. O botão direito apaga só nela. Shift também funciona com a borracha. Esc oculta a grade e a marca vermelha dos sólidos. Ctrl+Z desfaz a última operação. Salve com Ctrl+S.

O nome e tamanho da célula valem para todas as camadas do mesmo mapa. Alterar o número seleciona ou cria outro plano ao clicar em Pintar. Excluir camada remove só o plano indicado desse mapa. Cada plano aceita até 65.536 blocos. Os pincéis pertencem ao projeto. Atualizar ou remover um deles preserva os blocos já pintados. Para modificar blocos existentes, pinte novamente. Cada sólido bloqueia a célula quadrada inteira, mesmo onde o desenho é transparente. Se houver dois sólidos sobrepostos, remover um mantém o outro ativo.

Abra **Mar-em-camadas.ely** para experimentar com uma boia sobre o mar. Projetos antigos preservam os blocos que ainda constam no arquivo. Se um bloco já foi substituído na versão anterior, procure o histórico da janela original ou uma cópia anterior. Sem essa cópia, repinte o trecho perdido. Se a versão antiga gravou mar e tubarão juntos, identifique primeiro os blocos misturados e repinte-os nas camadas separadas. Não salve o novo formato em versões anteriores, pois elas não conhecem a paleta e os vínculos entre planos.

## Sons e canais

O mixer aceita WAV PCM mono ou estéreo de 8 e 16 bits. O volume geral e os grupos Efeitos, Música, Ambiente e Interface variam de 0 a 100. O silêncio geral só afeta o projeto. **Fonte de áudio…** é opcional e preserva o método antigo PlaySound(). Para pedir um som pelo nome, chame PlayAudio("Sino.wav"). Em caso de nomes repetidos inclua o caminho virtual, por exemplo PlayAudio("Sons/Sino.wav"). A chamada retorna false se não houver correspondência única.

    PlayAudio("Mar.wav", AudioChannel.Ambience, 0.35f, true, 0f);
    StopChannel(AudioChannel.Ambience);

O terceiro argumento é o ganho de 0 a 1, depois repetição e panorama de −1 a 1. Canais disponíveis: Effects, Music, Ambience e Interface. Uma nova faixa Music substitui a anterior. Até 32 vozes são misturadas em estéreo a 44.100 Hz. Os testes automatizados usam amostras em memória, sem alterar o volume do Windows.

## Controles por ações

Em **Jogo → Controles por ação**, altere os comandos do projeto sem reescrever os scripts. Selecione uma ação e clique na ligação principal ou alternativa. Pressione a tecla desejada ou clique com o mouse na área de captura. Esc cancela a captura. Uma mesma tecla pode servir em mais de uma ação. O painel avisa quando há compartilhamento. Use Limpar para remover uma ligação e Aplicar para persistir as mudanças.

O exemplo moderno do veleiro usa os nomes Esquerda, Direita, Cima, Baixo e Girar. Mudar o nome de uma ação exige revisar os scripts que a procuram. A tecla física antiga continua disponível por Key(Keys.D) nos scripts legados.

    int dx = Input.Axis("Esquerda", "Direita");
    if (Input.Pressed("Interagir")) Log("Interação");
    if (Input.Held("Principal") && Input.PointerInside)
        Log(Input.Pointer.ToString());

Input.Released indica a soltura. Input.HeldSeconds informa a duração da pressão em segundos. Input.Has verifica se o nome existe. Input.Pointer é a posição do cursor em coordenadas do mundo. Input.Wheel mede a roda no quadro atual. Pressed e Released podem ser verdadeiros no mesmo quadro para um clique curto. O foco perdido limpa o teclado e o mouse.


## Física e contatos

Em **Cena → Gravidade** ajuste a aceleração da cena em pixels por segundo ao quadrado. Y positivo aponta para baixo. Selecione um objeto e abra **Componentes → Corpo físico**. Ative **Colisível** no inspetor. O modo Manual preserva o deslocamento direto por scripts. Cinemático integra a velocidade. Dinâmico acrescenta gravidade, força e arrasto. A forma circular usa metade da menor dimensão do colisor. A caixa permanece alinhada aos eixos. O grupo vai de 0 a 15. Cada máscara precisa conter o bit do grupo do outro corpo. O valor 65535 permite todos os grupos.

Use `Self.Body.Impulse(0,-300)` para saltar quando `Self.Body.Grounded` for verdadeiro. Aplique forças contínuas em `FixedUpdate(float dt)` a 120 Hz. As velocidades são integradas nesses passos e a trajetória total é varrida uma vez por quadro. A detecção não resolve rotações físicas ou pilhas complexas. Para contatos sólidos use `OnCollisionEnter(Contact2D hit)`, `OnCollisionStay` e `OnCollisionExit`. Verifique `hit.IsTile` e `hit.IsBoundary` antes de acessar `hit.Other`. Um gatilho usa `OnTriggerEnter(Item other)`, `OnTriggerStay` e `OnTriggerExit` sem bloquear.


## Eventos e depuração

Durante o teste no editor, F6 alterna pausa e execução, F7 simula 1/60 de segundo e mantém a pausa, F8 mostra tempo de lógica e desenho, objetos, scripts, eventos e contatos. F9 abre os últimos 200 registros. A média em fps usa o intervalo entre pulsos de simulação. O tempo de desenho mede a renderização da cena antes do painel. O mixer acompanha a pausa.

Em um componente, use `Emit("coleta", 1, Self.Nome);`. Outro componente pode implementar

```cs
public override void OnEvent(SceneEvent mensagem)
{
    if (mensagem.Name != "coleta") return;
    Log(mensagem.Text + " vale " + mensagem.Value);
    PauseEditor("Inspecionar o quadro da coleta");
}
```

A fila é local à cena. Depois da física os componentes ainda presentes recebem os eventos em ordem, inclusive os que eles mesmos enviaram. Respostas entram no fim da fila. Há limite de 1024 entregas de eventos por quadro para detectar ciclos. PauseEditor só pausa no editor. A execução de C# continua exigindo confiança e tem as permissões locais do usuário.

## Verificação do executável

Execute `MeuJogo.exe --verificar` e confira o código de saída do processo. Zero indica que o pacote abriu e desenhou as cenas e encontrou os cabeçalhos dos módulos vinculados. O modo não executa os componentes C# e não garante a lógica de jogo. O lançamento normal solicita confiança antes de executar scripts. A exportação é feita em um arquivo temporário ao lado do destino e publicada por substituição depois de compilar.


## Medições reproduzíveis

Execute o editor com `--medir` numa pasta gravável. O programa cria uma subpasta com identificador único e grava desempenho.csv. Ele desenha em um bitmap de 960 × 540, com cena de 8192 × 8192, câmera de 960 × 540, nove camadas, um terço dos objetos com colisor e um em quinze cinemático. São 30 quadros de aquecimento e 360 medidos em cada tamanho de cena. A duração lógica usa um passo de simulação de 1/60 s. Os tempos de CPU observados são medidos com Stopwatch e incluem variações do sistema. Não representam a taxa de atualização do monitor nem uma garantia de desempenho em outro computador.


No inspetor, clique com o botão direito em um script vinculado. **Desativar componente** conserva campos e posição na lista. A tecla Espaço alterna o estado e Alt com seta para cima ou para baixo ajusta a ordem dentro daquele objeto. Um componente desativado não recebe eventos. Somente os módulos com pelo menos um vínculo ativo são compilados para o jogo.

### Ensaio de estabilidade

`--estabilidade 4` executa quatro sequências geradas com sementes conhecidas, nas resoluções 640 × 360, 960 × 540, 1280 × 720 e 900 × 600. Cada sequência roda duas vezes por 600 quadros, reproduzindo mudanças de teclado, passo temporal, zoom, deslocamento, limites e zona morta. A rotina compara assinaturas de posição, câmera, áudio e amostras da imagem, além de validar pontuação, som e remoção de cristais em cada quadro. O mixer produz amostras em memória sem alto-falantes. O teste prossegue depois de tocar em minas para exercitar o motor, sem usar o bloqueio da tela de fim de jogo. O CSV registra memória, recursos GDI, identificadores de sistema e tempo real por par.


## Filtragem por cena

Em **Cena → Câmera do jogo**, alterne **Pixels nítidos • rápido** e observe a prévia inferior antes de aplicar. Este filtro usa o pixel de origem mais próximo. É adequado para pixel art e evita o custo de suavizar grandes fundos ampliados. Ao desmarcá-lo, os sprites comuns usam interpolação suave. Folhas recortadas conservam pixels nítidos para impedir vazamento de quadros vizinhos. O exemplo novo usa o filtro rápido. Projetos anteriores continuam com o padrão suave.

O parâmetro `--filtros` compara os dois modos em três resoluções e três ampliações. Os resultados são tempos de desenho em bitmap, medidos com o relógio de alta resolução da máquina local. Cenas com muitos sprites, imagens rotacionadas e efeitos de transparência têm custos diferentes.


## Rota das Estrelas

Escolha **Arquivo → Exemplo • Rota das Estrelas** ou abra Rota-das-Estrelas.ely. Salve uma cópia antes de modificar. O exemplo contém dois cenários, seis instâncias do prefab Prisma de luz, uma folha com doze quadros, um mapa de recifes e uma câmera que segue o barco. No inspetor de um cristal, abra Animação para alterar Brilho. No barco, edite Travessia.cs para alterar o destino.

Use WASD ou as setas. Espaço gira a vela. No Canal do Norte, passe por baixo da primeira fileira de rochas e por cima da segunda. No Farol de Íris, inverta esse caminho. Colete três prismas por fase. Cada cristal toca Sino.wav, atribui um ponto e emite o evento prisma. A travessia consulta o progresso e solicita a próxima cena. Ao entrar nela, pontuação e objetivos recomeçam do zero. A segunda fase termina com a vitória. Esc encerra o teste ou o jogo exportado. F5 no jogo exportado reinicia a partida. O motor solicita autorização antes de executar os scripts de uma nova cena.


## Histórico e edição de C#

Em **Editar → Histórico de edições**, a seta indica a etapa atual e a marca de seleção indica o último salvamento, se ainda estiver no histórico. Clique para visualizar a miniatura de sprites e os totais de recursos. Voltar à etapa restaura os blocos e scripts junto com a cena. O próximo comando de edição descarta as etapas futuras. Fechar sem escolher uma etapa mantém o documento atual.

Dentro do editor C#, Ctrl+F abre a busca. F3 e Shift+F3 circulam pelos resultados sem diferenciar maiúsculas e minúsculas. Ctrl+G vai para uma linha. F6 compila para verificar o código. Um clique duplo sobre uma mensagem de erro com linha e coluna leva ao local indicado. Ctrl+S aplica as mudanças ao projeto em memória. Feche o editor C# e use Ctrl+S na janela principal para salvar o .ely.


## Organização de cenas

Abra **Cena → Duplicar cena** para gerar uma cópia independente de objetos, camadas, mapas e colisores. A câmera segue o objeto correspondente da cópia. Recursos da biblioteca, arquivos de código e modelos de prefab continuam compartilhados entre cenas. Os comandos para mover cenas alteram a ordem do seletor. Excluir cena pede confirmação e pode ser desfeito. Depois de mudar nomes ou excluir uma cena, revise chamadas C# a LoadScene e campos de destino.

**Cena → Iniciar exportação nesta cena** fixa o início do jogo. Assim, você pode exportar enquanto edita outra cena. Para voltar ao comportamento anterior, escolha **Iniciar na cena aberta ao exportar**. O teste com F5 no editor sempre inicia na cena que você está editando.


## Cristais anteriores e placar

Na primeira prévia, o cristal registrava a coleta, usava o áudio associado ao objeto e dependia do motor para os pontos. Para atualizar uma cópia abra **Jogo → Atualizar cristal da primeira prévia**. O comando reconhece o modelo antigo sem alterações, ignora scripts personalizados, exige Sino.wav e pede confirmação. Ctrl+Z desfaz. No C# personalizado, use `AddScore(1)` e `PlayAudio("Sino.wav")` explicitamente antes de `CompleteGoal()`. Se houver dois recursos homônimos, identifique o arquivo por pasta, como `PlayAudio("Sons/Sino.wav")`. O código antigo permanece como estava até você aceitar a atualização.

Todo Behaviour recebe o mesmo `Hud` durante uma cena. O painel é reiniciado na próxima cena. Uma configuração possível em Start é

```cs
Hud.Caption = SceneName;
Hud.GoalLabel = "Prismas";
Hud.ScoreLabel = "Luz";
Hud.WinText = "Travessia completa!";
Hud.Notify("Use as setas para navegar", 4f);
```

`Hud.ShowScore` e `Hud.ShowGoals` configuram os contadores. `Hud.AutomaticVictory = false` deixa o fim da fase sob responsabilidade dos componentes. Use `EndGame("Chegada")` ou `LoadScene("Porto")`. `Hud.Accent` recebe System.Drawing.Color. O aviso dura o tempo de simulação solicitado e não avança durante a pausa.

## Teste externo da rota

`--travessias 32` gera uma cópia de laboratório do exemplo original, com entrada simulada, e executa as DLLs do jogo em processo separado. O conjunto combina oito tamanhos e quatro passos de simulação. Cada partida verifica as duas fases, o alvo da câmera, as animações, o contador de sons e pontos, a passagem e a vitória. O som é misturado em memória. A separação de fases no teste dispensa interação humana apenas no programa especial gerado a partir da demonstração interna. O jogo distribuído não aceita essa opção para executar scripts do projeto.


## Criar objetos por código

No editor, selecione um objeto e use **Editar → Criar prefab da seleção**. No exemplo Rota das Estrelas, o modelo pronto chama-se Modelos/Prisma de luz. Para colocá-lo por script, numa cópia do projeto, use por exemplo

```cs
public override void Update(float dt)
{
    if (Input.Pressed("Interagir"))
    {
        Item novo = Spawn("Modelos/Prisma de luz", Self.X + 80, Self.Y);
        novo.Nome = "Prisma extra";
    }
}
```

A função devolve uma cópia editável e agenda a entrada no próximo quadro. A nova instância tem identidade e campos próprios. Seus componentes são inicializados antes da atualização desse quadro. `Destroy(novo)` antes da entrada cancela a criação. Para remover o próprio objeto, use `DestroySelf()`. A retirada é concluída depois dos contatos físicos. O motor chama Stop uma vez nos componentes ativos removidos. Uma meta ainda pendente é cancelada se o objeto for removido antes de CompleteGoal. Não há alteração no modelo ou na cena em edição. São permitidos até 1024 agendamentos por quadro.

Use nomes únicos ou o caminho completo da biblioteca. O exportador inclui os componentes habilitados em prefabs, mesmo que nenhuma instância esteja colocada na cena. A confirmação de confiança lista os scripts dos prefabs que o código da cena pode criar. Uma falha de compilação de um desses arquivos impede o teste.

## Inspeção durante a partida

F10 abre a lista de objetos ativos no editor. A simulação fica pausada durante a consulta. O painel mostra o corpo físico, contatos, dados da animação, ações pressionadas e campos primitivos da instância do script. Ele não avalia propriedades ou métodos do jogo para exibir valores. Fechar restaura o estado anterior. Se a partida já usava F9 ou F10 como comando, use Ctrl+F9 para o console e Ctrl+F10 para inspecionar.


## Jardins do Céu

Em **Arquivo → Exemplo • Jardins do Céu**, abra o cenário de plataforma. Também é possível abrir o .ely na pasta Exemplos. Caminhe com A e D ou as setas. Salte com Espaço ou Z. Colha as seis flores e salte um pouco antes de cada degrau. Se parar ao lado de uma parede, ainda é possível saltar para cima e continuar.

Nilo usa um corpo dinâmico e um colisor menor que a arte. O script Correio.cs controla velocidade e impulso vertical, guarda um pedido de salto por 120 ms e permite saltar por 90 ms depois de sair de uma borda. Altere Velocidade e Salto no botão Campos. A animação Corrida é pausada ao parar ou saltar. O arquivo Flor.cs adiciona 1 ponto e emite o evento flor, que o Correio usa para mostrar um aviso. O mapa é composto por blocos de 32 pixels. A camada de fundo acompanha 21% do deslocamento horizontal da câmera e os pinheiros acompanham 52%.


## Gráfico e exportação de medições

Use **F8** no teste. Cada barra representa um quadro desenhado, com tempo de lógica em verde e tempo de desenho em violeta. A linha de 16,7 ms corresponde ao orçamento aproximado de um quadro a 60 Hz. O gráfico mostra os últimos 120 quadros e satura visualmente perto de 33,3 ms. A legenda mede a taxa dos pulsos da simulação. Avançar com F7 usa 1/60 de segundo simulado, portanto o valor mostrado nesse caso não mede a velocidade real da tela.

Após Esc, **Jogo → Exportar medições do último teste** salva até 600 amostras da última cena executada. A coleta funciona mesmo com o gráfico oculto. Os valores completos são registrados em milissegundos. Cada linha inclui contagens de objetos, scripts, sprites visíveis, blocos, pares de colisão testados, contatos e eventos. Repinturas do mesmo quadro são ignoradas. O tempo de lógica abrange a simulação Motion, incluindo scripts, animação e física. O desenho é medido antes de compor o painel de depuração.

### Reproduzir as verificações

No Windows com .NET Framework 4.x e PowerShell, extraia o ZIP dos fontes por completo e execute `.\Compilar.ps1` na pasta extraída. Ele usa o compilador instalado em Framework64, recria o ícone, compila o editor e executa a regressão sem som, gravando os resultados em tests/runs. Para gerar apenas o programa use `.\Compilar.ps1 -SomenteCompilar`. Os scripts da biblioteca usam o compilador C# do .NET Framework, com sintaxe compatível com C# 5. O programa não exige navegador nem servidor.

O parâmetro `--saltos 32` produz o equivalente à matriz de travessias para Jardins. Um em cada cinco percursos usa passos de tempo variáveis. Variações incluem o andamento do personagem, impulso, zoom, posição do salto, câmera e teclas alternativas. A simulação não emite som no dispositivo. O CSV pode ser conferido por `.\Auditar.ps1 -Arquivo .\saltos.csv -Esperado 32 -Relatorio .\resultado.md`. O arquivo .csv fica na subpasta de ensaio identificada por um código único. O parâmetro `--oficina 4` exercita gravação e leitura isoladas em quatro sessões do editor. Não execute esses ensaios em pastas de projetos pessoais. Use uma pasta nova e gravável.


## Ajuda integrada

Em **Janela**, escolha **Manual do editor** ou **Referência de C#**. Os dois documentos fazem parte do executável e podem ser consultados offline. Dentro do editor de script, selecione um nome como Spawn ou PlayAudio e pressione F1. Ctrl+F seleciona a pesquisa e F3 procura outra ocorrência na seção atual. Esc fecha a consulta.


## Reiniciar o teste C#

A autorização é solicitada a cada teste com scripts habilitados. Para acelerar reinícios, o editor reutiliza a compilação de um arquivo com o mesmo nome e texto. Cada objeto continua recebendo uma instância nova. O reaproveitamento é desativado para módulos com inicializador de tipo ou campos estáticos que não sejam constantes. O editor guarda até 48 entradas, limitadas a fontes com até 250 mil caracteres. O .NET Framework pode manter módulos antigos no processo até fechar o editor. A exportação sempre recompila os arquivos ativos. Um módulo já verificado não dispensa a revisão e a confirmação do código antes de rodar.



