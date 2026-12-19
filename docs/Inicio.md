# Astéria Engine @VERSION@ • Guia de início

## Abrir e criar

1. Dê dois cliques em **AsteriaEngine.exe**. Não é preciso internet nem navegador. O programa abre um exemplo local com o cristal selecionado.
2. Escolha **Arquivo → Novo projeto** para começar vazio. Informe o nome, a largura e a altura do mundo. É possível mudar as dimensões por cena.
3. Crie pastas em **Projeto**, importe uma imagem PNG e solte-a na área de edição. Arraste os cantos da seleção para mudar a escala. O círculo acima da caixa gira o objeto. A roda amplia e o botão central arrasta a vista.
4. No inspetor escolha **+ Novo** para criar um componente C# e vinculá-lo. Use **Campos** para parâmetros públicos. Em **Componentes**, configure movimento ou corpo físico sem escolher papéis da demonstração.
5. **Cena → Câmera do jogo** define o que o jogador vê. **Usar seleção** segue o objeto selecionado. A moldura pode ser ligada em **Cena → Mostrar enquadramento**. A cor, a opacidade, o zoom e as duas zonas mortas ficam no painel.
6. Salve com **Ctrl+S**. Para editar um projeto antigo, prefira **Salvar como** em um arquivo novo.
7. Use **F5** para testar. Aceite a execução de C# somente se conhecer os arquivos listados. O código tem as permissões locais da sua conta. **Esc** volta ao editor.
8. Use **Compilar e executar** para escolher o destino de um jogo Windows independente. Cenas, imagens, sons e componentes compilados seguem dentro do .exe. Ele ainda requer o .NET Framework do Windows.

## Exemplos

- **Enseada-CSharp** ensina a programar o cristal. Clique duas vezes nele para estudar o som, o ponto e a remoção. No teste, use as setas ou WASD para recolher cinco cristais sem encostar nas minas. Espaço gira o barco.
- **Rota-das-Estrelas** demonstra dois mapas e transição programada. Colete três prismas por cena. Na primeira, contorne as rochas por baixo e depois por cima. Na segunda, inverta o caminho.
- **Jardins-do-Ceu** demonstra plataforma, física, animação e paralaxe. Use A e D ou as setas para andar e Espaço ou Z para saltar. Recolha as seis flores.

Em **Exemplos**, cada jogo tem um .ely para editar e um .exe para jogar. Os arquivos de animação, câmera personalizada e mapa demonstram recursos individuais. A abertura de um .ely não executa seus scripts.

- Mar-em-camadas.ely mostra a paleta de pincéis e blocos sobrepostos. Pressione B e consulte **Mar e tubarão em camadas** no manual.

## Consultar e depurar

No editor de código, selecione um termo e pressione F1 para localizar a documentação. O menu **Janela** também abre o manual e a referência C#. Durante o teste, F6 pausa, F7 avança um quadro, F8 mostra medições, F9 abre o console e F10 inspeciona objetos. Ao encerrar, use **Jogo → Exportar medições do último teste** para salvar um CSV.

## Conteúdo e requisitos

A pasta Evidencias contém capturas e registros. Manual.md descreve as ferramentas. API.md descreve as classes e chamadas C#. Fontes.zip inclui o projeto de compilação, os testes, os exemplos de compatibilidade e os documentos incorporados. O código utiliza WinForms, GDI+, o compilador C# do .NET Framework e o serviço local de áudio do Windows. A compilação foi testada no Windows desta estação, com o compilador instalado em Framework64. Não houve ensaio em outros sistemas operacionais.



