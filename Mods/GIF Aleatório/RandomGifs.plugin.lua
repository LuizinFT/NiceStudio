-- NiceStudio GIFs Aleatórios
-- The user imports GIF files as AnimatedImage assets in Roblox Studio.
-- AnimatedImage is currently a Studio beta feature.

local toolbar = plugin:CreateToolbar("NiceStudio Mods")
local toggleButton = toolbar:CreateButton(
    "GIFs Aleatórios",
    "Abrir o visualizador de GIFs do NiceStudio",
    ""
)

local widgetInfo = DockWidgetPluginGuiInfo.new(
    Enum.InitialDockState.Float,
    false,
    false,
    440,
    390,
    340,
    300
)

local widget = plugin:CreateDockWidgetPluginGui("NiceStudio_RandomGifs", widgetInfo)
widget.Title = "GIFs Aleatórios"

local background = Instance.new("Frame")
background.Size = UDim2.fromScale(1, 1)
background.BackgroundColor3 = Color3.fromRGB(20, 24, 35)
background.BorderSizePixel = 0
background.Parent = widget

local title = Instance.new("TextLabel")
title.Size = UDim2.new(1, -20, 0, 28)
title.Position = UDim2.fromOffset(10, 8)
title.BackgroundTransparency = 1
title.Text = "GIF atual: cyberleekedit"
title.TextColor3 = Color3.fromRGB(235, 239, 248)
title.Font = Enum.Font.GothamBold
title.TextSize = 15
title.Parent = background

local preview = Instance.new("ImageLabel")
preview.Name = "AnimatedGif"
preview.Size = UDim2.new(1, -24, 1, -128)
preview.Position = UDim2.fromOffset(12, 42)
preview.BackgroundColor3 = Color3.fromRGB(12, 15, 22)
preview.BorderSizePixel = 0
preview.ScaleType = Enum.ScaleType.Fit
preview.Image = ""
preview.Parent = background

local status = Instance.new("TextLabel")
status.Size = UDim2.new(1, -20, 0, 42)
status.Position = UDim2.new(0, 10, 1, -76)
status.BackgroundTransparency = 1
status.TextWrapped = true
status.TextXAlignment = Enum.TextXAlignment.Left
status.TextYAlignment = Enum.TextYAlignment.Center
status.TextColor3 = Color3.fromRGB(178, 190, 214)
status.Font = Enum.Font.Gotham
status.TextSize = 11
status.Text = "Importe cyberleekedit.gif como AnimatedImage e cole o ID abaixo."
status.Parent = background

local assetBox = Instance.new("TextBox")
assetBox.Size = UDim2.new(1, -118, 0, 28)
assetBox.Position = UDim2.new(0, 10, 1, -34)
assetBox.BackgroundColor3 = Color3.fromRGB(31, 38, 55)
assetBox.BorderSizePixel = 0
assetBox.TextColor3 = Color3.fromRGB(235, 239, 248)
assetBox.PlaceholderText = "IDs do AnimatedImage, separados por vírgula"
assetBox.Text = tostring(plugin:GetSetting("NiceStudio_GifAssetIds") or "")
assetBox.ClearTextOnFocus = false
assetBox.Font = Enum.Font.Code
assetBox.TextSize = 12
assetBox.Parent = background

local playButton = Instance.new("TextButton")
playButton.Size = UDim2.fromOffset(98, 28)
playButton.Position = UDim2.new(1, -108, 1, -34)
playButton.BackgroundColor3 = Color3.fromRGB(37, 99, 235)
playButton.BorderSizePixel = 0
playButton.TextColor3 = Color3.new(1, 1, 1)
playButton.Text = "Sortear GIF"
playButton.Font = Enum.Font.GothamBold
playButton.TextSize = 12
playButton.Parent = background

local animationPlayer = nil
local lastAssetId = nil

local function getAnimationPlayer()
    if animationPlayer and animationPlayer.Parent then
        return animationPlayer
    end

    local ok, result = pcall(function()
        return Instance.new("AnimationPlayer")
    end)

    if not ok then
        return nil, "AnimatedImage não está disponível. Ative File > Beta Features > AnimatedImage e reinicie o Studio."
    end

    animationPlayer = result
    animationPlayer.Name = "NiceStudioAnimationPlayer"
    animationPlayer.Loop = true
    animationPlayer.AutoPlay = true
    animationPlayer.Parent = preview
    return animationPlayer
end

local function readAssetIds()
    local ids = {}
    for token in string.gmatch(assetBox.Text, "%d+") do
        table.insert(ids, token)
    end
    return ids
end

local function chooseRandomId(ids)
    if #ids == 0 then
        return nil
    end
    if #ids == 1 then
        return ids[1]
    end

    local candidates = {}
    for _, id in ipairs(ids) do
        if id ~= lastAssetId then
            table.insert(candidates, id)
        end
    end
    if #candidates == 0 then
        candidates = ids
    end
    return candidates[math.random(1, #candidates)]
end

local function playRandomGif()
    local ids = readAssetIds()
    local assetId = chooseRandomId(ids)
    if not assetId then
        status.Text = "Importe cyberleekedit.gif como AnimatedImage e informe o ID numérico."
        return
    end

    local player, errorMessage = getAnimationPlayer()
    if not player then
        status.Text = errorMessage
        return
    end

    local ok, err = pcall(function()
        player:Stop()
        player.AnimationContent = "rbxassetid://" .. assetId
        player.Loop = true
        player.AutoPlay = true
        player:Play()
    end)

    if not ok then
        status.Text = "Não foi possível iniciar o GIF: " .. tostring(err)
        return
    end

    lastAssetId = assetId
    plugin:SetSetting("NiceStudio_GifAssetIds", assetBox.Text)
    title.Text = "GIF atual: " .. (assetId == ids[1] and "cyberleekedit" or "AnimatedImage " .. assetId)
    status.Text = #ids == 1
        and "Reproduzindo cyberleekedit em loop. Adicione mais IDs para sortear entre vários GIFs."
        or ("GIF sorteado: " .. assetId .. " · " .. #ids .. " item(ns) na lista.")
end

playButton.Activated:Connect(playRandomGif)

widget:GetPropertyChangedSignal("Enabled"):Connect(function()
    if not widget.Enabled and animationPlayer then
        pcall(function()
            animationPlayer:Pause()
        end)
    elseif widget.Enabled and assetBox.Text ~= "" then
        task.defer(playRandomGif)
    end
end)

toggleButton.Click:Connect(function()
    widget.Enabled = not widget.Enabled
end)
