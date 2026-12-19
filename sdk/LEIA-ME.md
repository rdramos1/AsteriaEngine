# Astéria SDK para C#

A versão está em VERSION. Este kit permite escrever jogos de computador com a DLL Asteria.Runtime.dll sem abrir o editor ou copiar o código do motor. Requer Windows 64 bits, .NET Framework 4.x com o compilador C# em Framework64 e PowerShell 7 para os scripts. Use sintaxe C# 5. A compilação funciona offline.

## Primeiro jogo

Extraia o ZIP para uma pasta nova. Abra o PowerShell nessa pasta. Copie **Modelo** por inteiro para um diretório novo, fora da pasta do kit e da engine. Cada jogo leva sua própria versão da biblioteca.

```powershell
if (Test-Path ..\MeuJogo) { throw 'Escolha uma pasta nova' }
Copy-Item .\Modelo ..\MeuJogo -Recurse
Set-Location ..\MeuJogo
.\CompilarJogo.ps1 -Testar
.\CompilarJogo.ps1 -Jogar
.\CompilarJogo.ps1 -Exportar -Testar
```

Edite src/Program.cs. Separe componentes em outros arquivos .cs dentro de src. Jogo.csproj também permite abrir o projeto em uma IDE com suporte ao .NET Framework. Para construir pelo terminal use CompilarJogo.ps1.

- **bin/Jogo.exe** usa a DLL ao lado do executável.
- **dist/Jogo.exe** incorpora o programa e o runtime. Recursos criados pelo código acompanham o programa. Imagens, sons, .ely e bibliotecas adicionais abertos do disco precisam ser distribuídos separadamente. Use AppDomain.CurrentDomain.BaseDirectory para resolver caminhos relativos à pasta do jogo.
- **-Testar** roda código do seu jogo com o argumento --teste. Mantenha um caminho de teste que termine sem abrir uma janela, com código zero para sucesso. Só execute projetos de confiança.

## Exemplo jogável

Na pasta Orion, execute `./CompilarJogo.ps1 -Jogar`. Em **Farol de Órion**, use as setas ou WASD para alcançar os três sinais dourados. Esc fecha a janela. O exemplo gera as artes em memória e usa gatilhos, pontuação e desenho sobre a cena. Com --teste ele pilota automaticamente, confere a imagem e valida a vitória.

## API do runtime externo

Importe `using Asteria;`. Project, Scene, Item, Asset e ControlAction são tipos globais. O ponto de entrada da janela deve ter [STAThread]. Consulte o exemplo completo em Modelo/src/Program.cs.

```csharp
var p = new Project();
p.Scenes.Add(new Scene { Name = "Porto", Width = 960, Height = 540 });
p.Add("Barco.png", File.ReadAllBytes("Barco.png"), false);
var barco = p.Place(0, 120, 270, 64, 40, 1, null);
barco.CameraTarget = barco.Collidable = true;
using (var game = new Game2D(p)) {
    game.Attach("Barco", () => new Movimento());
    game.Start();
    game.Run("Porto");
}
```

O trecho requer System.IO, um arquivo Barco.png e o componente Movimento do modelo. O caminho relativo do exemplo é resolvido no diretório de trabalho. Project.Place recebe índice da arte, centro X/Y, largura, altura, camada e papel legado, que pode ser null. O nome inicial é o da imagem sem extensão. Para WAV PCM use p.Add(nome, bytes, true).

| Chamada | Uso |
|---|---|
| new Game2D(project) | Requer ao menos uma cena. Configure controles e recursos antes de iniciar. A aplicação é responsável pelo projeto e pelas imagens. |
| Attach(nome, fábrica) | Antes de Start, registre uma fábrica que retorne uma nova instância de Behaviour por objeto com aquele nome exato. Vários objetos podem compartilhar o nome. |
| Start() | Copia os objetos da cena inicial, inicializa física e câmera e chama os componentes. Run e Step iniciam automaticamente se necessário. |
| Run(título, largura, altura) | Janela WinForms com simulação de 60 passos por segundo. O tamanho padrão é 960 × 540. Esc encerra. |
| SetKey(Keys.Right, true) e Step(1f/60) | Entrada e avanço manual, inclusive em testes sem janela. Solte a tecla com false. O intervalo aceito é maior que zero e no máximo 0,25 segundo. |
| Draw(graphics, tamanho) | Desenha no Graphics informado. Overlay recebe Graphics e Size após o desenho do mundo. Use para o placar, avisos e resultado. |
| Find(nome) | Retorna o primeiro objeto ativo com o nome ou null. Durante a execução altere as cópias ativas. |
| LoadScene(nome) | Retorna false para uma cena ausente. A troca acontece no próximo Step e reinicia a pontuação. |
| Score, Result, Hud, Input, Camera | Consulte estado, resultado, interface, ações e câmera. A vitória automática pode ser desligada em Hud.AutomaticVictory. |
| Muted, Logger, Dispose() | Desative novos sons, redirecione mensagens e libere o runtime ao terminar. Use using. |

## Componentes C#

Start prepara o objeto. Update(float dt) roda por passo. FixedUpdate(float step) acompanha a física. Stop é chamado na remoção ou saída. Use Self, Player, Move(dx,dy), Input.Axis("Esquerda","Direita") e Input.Pressed("Pular"). Configure Collidable nos dois objetos e IsTrigger no sensor. OnTriggerEnter(Item other) recebe a entrada. Para sólidos use OnCollisionEnter(Contact2D contato).

RegisterGoal e CompleteGoal controlam progresso. AddScore(1) soma um ponto explicitamente. PlayAudio("Sino.wav") solicita um recurso pelo nome. DestroySelf agenda a remoção. Emit e OnEvent enviam e recebem eventos. Spawn procura o nome de um prefab no projeto.

**Compatibilidade.** Project.Load(arquivo) lê dados .ely. O SDK externo não compila textos C# contidos no arquivo, não vincula automaticamente os componentes do inspetor e não aplica seus campos. Registre as classes compiladas pelo jogo via Attach. Ações de depuração específicas do editor, o comportamento automático de papéis antigos e a apresentação do HUD não são reproduzidos automaticamente. PauseEditor encaminha a mensagem ao Logger. API-editor.md descreve a API de scripts do editor para consulta complementar.

## Atualização independente

Extraia o novo SDK em outro diretório e feche o seu jogo. A partir da raiz do novo kit, rode os comandos abaixo ajustando o caminho.

```powershell
.\Atualizar.ps1 -Projeto ..\MeuJogo
Set-Location ..\MeuJogo
.\CompilarJogo.ps1 -Testar -Exportar
```

O script substitui apenas lib/Asteria.Runtime.dll e lib/VERSION. A versão anterior da DLL fica em lib/Asteria.Runtime.dll.anterior até a próxima substituição. Para reverter, use o Atualizar.ps1 do kit antigo. O projeto, as ferramentas e os arquivos de jogo continuam sob seu controle. Confira o histórico de mudanças antes de atualizar.

## Instrução para outro chat

“Extraia o Astéria SDK em uma pasta nova. Leia LEIA-ME.md e copie Modelo para um projeto independente. Desenvolva o jogo em C# usando lib/Asteria.Runtime.dll. Não altere o motor. Preserve a opção --teste, valide a jogabilidade e execute CompilarJogo.ps1 -Testar -Exportar. Entregue o projeto e o executável com os recursos necessários.”
