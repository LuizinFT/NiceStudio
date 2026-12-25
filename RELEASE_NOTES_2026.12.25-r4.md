# NiceStudio 2026.12.25 — correção do Visual Vidro

## Windows

- Corrige o mod Visual Vidro para não redimensionar, mover ou reordenar janelas internas do Roblox Studio.
- Remove a expansão periódica do viewport que entrava em conflito com o gerenciador de docks do Studio/Qt e quebrava o layout.
- Mantém o efeito de vidro/desfoque limitado ao fundo dos painéis detectados, preservando textos e controles.
- Preserva a configuração do usuário (Opacidade=40, Desfoque=1).
- Validado com compilação C# e execução do auxiliar no Roblox Studio: aplicação do vidro registrada com layout nativo preservado, sem repetição da rotina de expansão.

## Release

Esta correção atualiza o código-fonte e o executável Windows no repositório. Não cria uma release binária isolada, para manter Windows e Linux alinhados na mesma versão.