[English](README.md) · **Português (Brasil)** · [Русский](README.ru.md)

# temp-monitor

App leve para Windows que mostra temperatura, uso e consumo de CPU e GPU, com mínimo/máximo,
um ícone na bandeja com a temperatura atual do CPU e gravação opcional em CSV.

Funciona em qualquer PC com Windows: CPU Intel ou AMD, GPU NVIDIA, AMD ou Intel (a GPU dedicada
tem prioridade sobre a integrada). Sensores com nomes desconhecidos caem na leitura mais quente.

## Requisitos
- Windows 10/11, .NET 10 (SDK para compilar, Desktop Runtime para rodar)
- **Driver PawnIO** para os sensores do CPU (uma vez só, precisa de admin):
  ```powershell
  winget install --id namazso.PawnIO -e
  ```
  Sem ele a GPU continua funcionando, mas a temperatura do CPU aparece como `—`.

## Como rodar
```powershell
dotnet run
```
O app pede permissão de administrador (necessária para ler os sensores do CPU).

## Gerar um exe único
```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```
Depois é só rodar `publish\TempMonitor.exe`.

## Uso
- Minimizar → vai para a bandeja. Clique duplo no ícone reabre; botão direito → Sair fecha o app.
- Cor do ícone: verde = ok, laranja = morno, vermelho = quente.
- "Gravar CSV" grava uma linha por segundo em `Documentos\TempMonitor\`. Os nomes das colunas
  são os mesmos em todos os idiomas.

## Idiomas
A interface está disponível em Português (Brasil), English e Русский. Na primeira execução ela
segue o idioma de exibição do Windows (Português (Brasil) quando o idioma não é suportado); para
trocar, use o seletor **Idioma** no rodapé da janela. A escolha fica salva.
