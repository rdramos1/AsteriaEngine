# Astéria Engine

Editor de jogos 2D para Windows em C# com WinForms e GDI+. A versão atual fica em [VERSION](VERSION). Mantenha **AsteriaEngine.exe** e **Asteria.Runtime.dll** juntos. A exportação incorpora o runtime no jogo.

## Criar um jogo em outro projeto

Consulte o [guia do SDK](sdk/LEIA-ME.md). Na raiz do repositório, rode `./sdk/Empacotar.ps1 -Recompilar` no PowerShell 7. O processo compila a engine, verifica a biblioteca e testa ambos os projetos em uma pasta independente. Em Distribuicao ficam AsteriaSDK.zip, Orion.exe, uma captura e os hashes. Entregue só o ZIP ao desenvolvedor do jogo.

## Compilar

No Windows com PowerShell 7 e o compilador do .NET Framework 4.x de 64 bits instalado, execute na raiz do repositório:

```powershell
.\Compilar.ps1
```

O comando gera o editor, executa a regressão em segundo plano e publica o binário na raiz se os testes passarem. Use `-SomenteCompilar` para pular a suíte. A pasta build recebe os intermediários e registros. Os testes com arquivos antigos só rodam quando as cópias locais em tests estiverem disponíveis.

## Usar

Crie uma cena ou abra um .ely. B abre a paleta. Selecione um mapa, uma camada e um pincel. F5 inicia a simulação. Autorize apenas código C# de confiança, que tem as permissões da sua conta. F1 abre a documentação integrada.

- **src** contém motor, editor, exportador, exemplos internos e testes.
- **docs** contém os modelos do manual e referência. O build substitui a versão nos documentos e no código.
- **tools** contém a geração do ícone e auditoria de partidas.
- **Exemplos**, **Evidencias**, **Historico** e **Projetos** são pastas locais fora do Git. Guarde seus jogos em Projetos. A pasta Historico inclui um índice e um restaurador para as entregas antigas.

## Próxima correção

Atualize VERSION, registre a mudança em CHANGELOG.md e rode a compilação completa. Confira o diff antes de criar o commit. Marque o commit aprovado com o número precedido por v. Mantenha o nome do executável estável.
