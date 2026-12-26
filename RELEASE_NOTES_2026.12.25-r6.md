# NiceStudio — correção de fluidez e Visual Vidro (2026.12.25-r6)

## Fluidez do Roblox Studio

- Removido o limite rígido de CPU de 20% por Job Object.
- Removida a alteração automática para prioridade BelowNormal.
- O monitor de mods não aplica mais throttling ao Roblox Studio.
- A sessão que já estava aberta teve o limite do Job Object desativado e a prioridade restaurada para Normal, sem fechar o projeto.

## Visual Vidro

- Mantida a expansão do viewport 3D real por trás dos docks.
- Transparência real via WS_EX_LAYERED e SetLayeredWindowAttributes, porque o AccentPolicy isolado não deixava alguns docks Qt visivelmente translúcidos.
- A opacidade é aplicada uma vez por dock principal, evitando alfa multiplicado nos subpainéis.
- Opacidade padrão 60%, desfoque desligado para manter a cena nítida.
- Creator Store, Explorer/Properties e o dock inferior recebem transparência.
- Os docks laterais e o inferior são trazidos para a frente do viewport após a expansão; Output e Import Queue não devem ficar cobertos.
- Limite de duas tentativas por geometria e guarda para janelas fora da área visível mantidos.

## Verificações

- Job Object em execução foi localizado e teve CPU hard-cap desativado; Roblox Studio voltou a PriorityClass Normal.
- Output foi reaberto no menu Window e confirmado como dock inferior visível.
- Teste alfa com opacidade 60 confirmou o cenário atrás dos docks e os textos ainda legíveis.
- A compilação Windows será validada antes de sincronizar o binário no repositório.
