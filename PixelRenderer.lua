local _, A = ...
function A.IdentityPosition()
    if A.db.identityAuto then return A.db.x+A.db.size+3,A.db.y end
    return A.db.identityX,A.db.identityY
end
function A.GeometryValid()
    local x,y=A.IdentityPosition()
    return not (A.db.x < x+A.db.identitySize and x < A.db.x+A.db.size and A.db.y < y+A.db.identitySize and y < A.db.y+A.db.size)
end
local function makePixel(name)
    local f=CreateFrame('Frame',name,UIParent)
    f:SetFrameStrata('TOOLTIP'); f:SetFrameLevel(1000); f:EnableMouse(false)
    local t=f:CreateTexture(nil,'OVERLAY'); t:SetAllPoints(f); t:SetColorTexture(0,0,0,1)
    return f,t
end
local function paint(t,c,which)
    c=c or {0,0,0}
    local d=A.diag
    d.paints=d.paints+1; d[which..'Paint']=A.Hex(c)
    local ok,err=pcall(t.SetColorTexture,t,c[1]/255,c[2]/255,c[3]/255,1)
    d[which..'PaintResult']=ok and 'ok' or tostring(err)
    if not ok then A.DiagError('paint.'..which,err) end
end
-- Read-only focus checks. ChatEdit_GetActiveWindow and named edit boxes are
-- fallbacks for Legion clients/addons without GetCurrentKeyBoardFocus.
-- Unknown or failed detection must never leave a spell signal enabled.
function A.IsTextInputBlocked()
    local reliable=false
    if type(_G.GetCurrentKeyBoardFocus)=='function' then
        local ok,box=pcall(_G.GetCurrentKeyBoardFocus)
        if not ok then return true,'GetCurrentKeyBoardFocus error' end
        reliable=true
        if box then return true,'keyboard focus: edit box' end
    end
    if type(_G.ChatEdit_GetActiveWindow)=='function' then
        local ok,box=pcall(_G.ChatEdit_GetActiveWindow)
        if not ok then return true,'ChatEdit_GetActiveWindow error' end
        reliable=true
        if box then return true,'active chat edit box' end
    end
    if _G.ACTIVE_CHAT_EDIT_BOX then return true,'ACTIVE_CHAT_EDIT_BOX' end
    local n=type(_G.NUM_CHAT_WINDOWS)=='number' and math.min(math.max(_G.NUM_CHAT_WINDOWS,1),50) or 10
    for i=1,n do
        local box=_G['ChatFrame'..i..'EditBox']
        if box and type(box.HasFocus)=='function' then
            local ok,focused=pcall(box.HasFocus,box)
            if not ok then return true,'chat HasFocus error' end
            reliable=true
            if focused then return true,'chat HasFocus' end
        end
    end
    if not reliable then return true,'input-focus API unavailable' end
    return false,'no active input'
end
local function blockSpellSignal(reason)
    A.inputGuardBlocked=true; A.inputGuardReason=reason
    A.currentID=nil; A.currentColor=nil; A.currentSource='пауза: '..tostring(reason)
    if A.texture then paint(A.texture,nil,'spell') end
end
local hookedChatBoxes={}
function A.InstallChatFocusHooks()
    local n=type(_G.NUM_CHAT_WINDOWS)=='number' and math.min(math.max(_G.NUM_CHAT_WINDOWS,1),50) or 10
    for i=1,n do
        local box=_G['ChatFrame'..i..'EditBox']
        if box and not hookedChatBoxes[box] and type(box.HookScript)=='function' then
            local ok=pcall(box.HookScript,box,'OnEditFocusGained',function() blockSpellSignal('chat focus event') end)
            if ok then hookedChatBoxes[box]=true end
        end
    end
end
function A.RefreshIdentity()
    if A.testMode then paint(A.identityTexture,{0,255,255},'identity'); return end
    local d,why
    if A.db.identityEnabled then d,why=A.GetIdentity() else why='выключен' end
    A.currentIdentity=d; A.identityError=why
    paint(A.identityTexture,d and d.color,'identity')
end
-- Name-based target selector. The desktop writes the exact localized NPC name
-- to TargetConfig.lua; no affix-name guessing, partial matches, Tab or macros.
local markerFrame
local visibleNameplateUnits={}
local function normalizedNpcName(value)
    if type(value)~='string' then return '' end
    return value:gsub('^%s+',''):gsub('%s+$','')
end
local function isExplosiveUnit(unit,cfg)
    if cfg.enabled~=true or type(unit)~='string' then return false end
    local wanted=normalizedNpcName(cfg.npcName)
    if wanted=='' or type(UnitExists)~='function' or type(UnitName)~='function' then return false end
    local existsOk,exists=pcall(UnitExists,unit)
    if not existsOk or not exists then return false end
    if type(UnitIsDeadOrGhost)=='function' then
        local ok,dead=pcall(UnitIsDeadOrGhost,unit)
        if ok and dead then return false end
    end
    if type(UnitCanAttack)=='function' then
        local ok,attackable=pcall(UnitCanAttack,'player',unit)
        if ok and attackable==false then return false end
    end
    local nameOk,name=pcall(UnitName,unit)
    if not nameOk or type(name)~='string' or name=='' then return false end
    -- Exact match is intentional: substring matching can select a different NPC.
    -- The second comparison only normalizes ASCII case; Cyrillic remains exact.
    return name==wanted or name:lower()==wanted:lower()
end
local function plateForUnit(unit)
    if type(C_NamePlate)=='table' and type(C_NamePlate.GetNamePlateForUnit)=='function' then
        local ok,plate=pcall(C_NamePlate.GetNamePlateForUnit,unit)
        if ok and plate then return plate end
    end
    return nil
end
-- Legion nameplate frames differ between Blizzard UI builds and replacement addons.
local function unitForPlate(plate)
    if type(plate)~='table' and type(plate)~='userdata' then return nil end
    local unit=plate.unitToken or plate.namePlateUnitToken
    local frame=plate.UnitFrame
    if type(unit)~='string' and frame then
        unit=frame.unit or frame.unitToken or frame.namePlateUnitToken
    end
    if type(unit)~='string' and type(plate.GetUnit)=='function' then
        local ok,value=pcall(plate.GetUnit,plate)
        if ok then unit=value end
    end
    if type(unit)=='string' and unit:match('^nameplate%d+
    if type(UnitIsUnit)~='function' then return false end
    local ok,selected=pcall(UnitIsUnit,'target',unit)
    return ok and selected==true
end
local function explosivePlate()
    local cfg=A.Explosive
    if type(cfg)~='table' or cfg.enabled~=true then return nil end
    local selectedPlate,selectedUnit
    local function consider(unit,plate)
        if not isExplosiveUnit(unit,cfg) then return nil end
        plate=plate or plateForUnit(unit)
        if not plate then return nil end
        if alreadySelected(unit) then
            selectedPlate=selectedPlate or plate
            selectedUnit=selectedUnit or unit
            return nil
        end
        return plate,unit
    end
    -- First use the visible-frame list, but do not assume one specific token field.
    if type(C_NamePlate)=='table' and type(C_NamePlate.GetNamePlates)=='function' then
        local ok,plates=pcall(C_NamePlate.GetNamePlates)
        if ok and type(plates)=='table' then
            for _,plate in pairs(plates) do
                local unit=unitForPlate(plate)
                if unit then
                    local found,foundUnit=consider(unit,plate)
                    if found then return found,foundUnit end
                end
            end
        end
    end
    -- Preserve event-provided tokens if GetNamePlates() is empty or partial.
    for unit in pairs(visibleNameplateUnits) do
        local found,foundUnit=consider(unit)
        if found then return found,foundUnit end
    end
    -- Last-resort scan for Legion's recycled nameplate unit tokens.
    for i=1,40 do
        local unit='nameplate'..i
        local found,foundUnit=consider(unit)
        if found then return found,foundUnit end
    end
    if selectedPlate and selectedUnit then return selectedPlate,selectedUnit end
end
local function hideExplosiveMarker()
    if markerFrame then markerFrame:Hide() end
end
function A.UpdateExplosiveMarker()
    local cfg=A.Explosive
    A.diag.explosiveEnabled=type(cfg)=='table' and cfg.enabled==true or false
    A.diag.explosiveNpcName=type(cfg)=='table' and cfg.npcName or ''
    -- Never leave a target marker active while the player is typing in chat
    -- or another edit box. If focus detection errors, fail closed.
    if type(A.IsTextInputBlocked)=='function' then
        local focusOk,blocked,reason=pcall(A.IsTextInputBlocked)
        if not focusOk or blocked then
            A.diag.explosiveUnit='input-blocked'
            A.diag.explosiveAnchor='none'
            A.diag.explosiveTargetState=not focusOk and 'input-focus-check-error' or ('input-focus-blocked:'..tostring(reason))
            hideExplosiveMarker()
            return
        end
    else
        A.diag.explosiveUnit='input-check-unavailable'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='input-focus-check-unavailable'
        hideExplosiveMarker()
        return
    end
    if type(cfg)~='table' or cfg.enabled~=true then
        A.diag.explosiveUnit='disabled'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='disabled'
        hideExplosiveMarker()
        return
    end
    if normalizedNpcName(cfg.npcName)=='' then
        A.diag.explosiveUnit='invalid-config'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='empty-npc-name'
        hideExplosiveMarker()
        return
    end
    local plate,unit=explosivePlate()
    if not plate or not unit then
        A.diag.explosiveUnit='not-found'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='no-visible-unmatched-nameplate'
        hideExplosiveMarker()
        return
    end
    if alreadySelected(unit) then
        A.diag.explosiveUnit=unit
        A.diag.explosiveTargetState='selected'
        hideExplosiveMarker()
        return
    end
    if not markerFrame then
        local r,g,b=tostring(cfg.marker or ''):match('^#(%x%x)(%x%x)(%x%x)$')
        if not r then
            A.diag.explosiveTargetState='invalid-marker-colour'
            return
        end
        markerFrame=CreateFrame('Frame',nil,UIParent)
        A.targetMarkerFrame=markerFrame -- read-only diagnostic handle; never exposed as a slash command
        markerFrame:SetFrameStrata('TOOLTIP'); markerFrame:SetFrameLevel(1010)
        markerFrame:EnableMouse(false)
        markerFrame:SetSize(18,18)
        local texture=markerFrame:CreateTexture(nil,'OVERLAY')
        texture:SetAllPoints(markerFrame)
        texture:SetColorTexture(tonumber(r,16)/255,tonumber(g,16)/255,tonumber(b,16)/255,1)
    end
    -- Marker is mouse-transparent and centred on the health bar, so Windows'
    -- left click passes through to WoW's normal secure nameplate hit target.
    local unitFrame=plate.UnitFrame
    local anchors={}
    if unitFrame then
        anchors[#anchors+1]={unitFrame.healthBar or unitFrame.HealthBar,'healthBar'}
        anchors[#anchors+1]={unitFrame.name or unitFrame.Name,'name'}
        anchors[#anchors+1]={unitFrame,'unitFrame'}
    end
    anchors[#anchors+1]={plate,'plate'}
    local cx,cy,anchorKind
    for _,candidate in ipairs(anchors) do
        local frame,kind=candidate[1],candidate[2]
        if frame and type(frame.GetCenter)=='function' then
            local centerOk,x,y=pcall(frame.GetCenter,frame)
            if centerOk and type(x)=='number' and type(y)=='number' then
                cx,cy,anchorKind=x,y,kind
                break
            end
        end
    end
    if type(cx)~='number' or type(cy)~='number' then
        A.diag.explosiveUnit=unit
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='nameplate-center-unavailable'
        hideExplosiveMarker()
        return
    end
    A.diag.explosiveUnit=unit
    A.diag.explosiveAnchor=anchorKind
    A.diag.explosiveTargetState='not-selected'
    -- Keep the marker parented to UIParent rather than the protected nameplate
    -- frame. Repositioning an unprotected overlay is safe during combat lockdown.
    markerFrame:ClearAllPoints()
    markerFrame:SetPoint('CENTER',UIParent,'BOTTOMLEFT',cx,cy)
    markerFrame:Show()
end
function A.TrackExplosiveNameplateEvent(event,unit)
    if type(unit)=='string' and unit:match('^nameplate%d+
    A.explosiveElapsed=(A.explosiveElapsed or 0)+elapsed
    if A.explosiveElapsed>=0.05 then
        A.explosiveElapsed=0
        local ok,why=pcall(A.UpdateExplosiveMarker)
        if not ok then A.DiagError('explosiveMarker',why); if markerFrame then markerFrame:Hide() end end
    end
    A.identityElapsed=(A.identityElapsed or 0)+elapsed
    if A.identityElapsed>=0.25 then A.identityElapsed=0; A.RefreshIdentity() end
    -- Test mode must not override the safety signal.
    local blocked,reason=A.IsTextInputBlocked()
    A.inputGuardBlocked=blocked; A.inputGuardReason=reason
    if blocked then A.elapsed=0; blockSpellSignal(reason); return end
    if A.testMode then
        paint(A.texture,{255,0,0},'spell'); paint(A.identityTexture,{0,255,255},'identity'); return
    end
    A.elapsed=(A.elapsed or 0)+elapsed
    if A.elapsed<1/60 then return end
    A.elapsed=0
    local id,source
    if A.db.enabled then id,source=A.GetHekiliRecommendation() else source='пиксель отключён' end
    local c,err
    if id then c,err=A.GetColor(id) end
    if id and not c then source=err end
    A.currentID=id; A.currentSource=source; A.currentColor=c
    paint(A.texture,c,'spell')
end
function A.SetTestMode(enabled)
    A.testMode=enabled
    if enabled then A.currentID=nil; A.currentColor=nil; A.currentSource='test mode'; A.currentIdentity=nil end
    A.DiagLog('testMode='..tostring(enabled))
    local ok,err=pcall(function() A.RefreshIdentity(); update(1) end)
    if not ok then A.DiagError('testMode',err) end
end
function A.InitPixel()
    A.frame,A.texture=makePixel('ApixPixel')
    A.identityFrame,A.identityTexture=makePixel('ApixIdentityPixel')
    if not A.GeometryValid() then A.db.identityAuto=true; A.Print('Пиксели перекрывались; включена автоматическая позиция identity.') end
    A.UpdatePixelGeometry()
    A.InstallChatFocusHooks()
    A.DiagLog('InitPixel')
    local ok,err=pcall(A.RefreshIdentity)
    if not ok then A.DiagError('initial identity',err) end
    A.frame:SetScript('OnUpdate',function(_,elapsed)
        local diag=A.diag
        diag.updates=diag.updates+1; diag.lastElapsed=elapsed
        if type(GetTime)=='function' then diag.lastUpdateTime=GetTime() end
        local success,why=pcall(update,elapsed)
        if not success then
            A.DiagError('OnUpdate',why)
            -- Fail closed: never leave an old command visible after an error.
            paint(A.texture,nil,'spell'); paint(A.identityTexture,nil,'identity')
        end
    end)
end
function A.UpdatePixelGeometry()
    local f=A.frame
    f:ClearAllPoints(); f:SetPoint('TOPLEFT',UIParent,'TOPLEFT',A.db.x,-A.db.y)
    f:SetSize(A.db.size,A.db.size); f:Show()
    local x,y=A.IdentityPosition(); local g=A.identityFrame
    g:ClearAllPoints(); g:SetPoint('TOPLEFT',UIParent,'TOPLEFT',x,-y)
    g:SetSize(A.db.identitySize,A.db.identitySize); g:Show()
    A.DiagLog('geometry: spell='..A.db.x..','..A.db.y..' size='..A.db.size..'; identity='..x..','..y..' size='..A.db.identitySize)
end
) then return unit end
    return nil
end
local function alreadySelected(unit)
    if type(UnitIsUnit)~='function' then return false end
    local ok,selected=pcall(UnitIsUnit,'target',unit)
    return ok and selected==true
end
local function explosivePlate()
    local cfg=A.Explosive
    if type(cfg)~='table' or cfg.enabled~=true then return nil end
    local selectedPlate,selectedUnit
    -- Prefer the actual visible list and skip already-selected duplicates.
    if type(C_NamePlate)=='table' and type(C_NamePlate.GetNamePlates)=='function' then
        local ok,plates=pcall(C_NamePlate.GetNamePlates)
        if ok and type(plates)=='table' then
            for _,plate in pairs(plates) do
                local unit=plate and (plate.unitToken or (plate.UnitFrame and plate.UnitFrame.unit))
                if isExplosiveUnit(unit,cfg) then
                    if not alreadySelected(unit) then return plate,unit end
                    selectedPlate,selectedUnit=plate,unit
                end
            end
        end
    end
    -- Compatibility fallback for recycled/high nameplate tokens.
    for i=1,40 do
        local unit='nameplate'..i
        if isExplosiveUnit(unit,cfg) then
            if not alreadySelected(unit) then
                local plate=plateForUnit(unit) or _G['NamePlate'..i] or _G[unit]
                if plate then return plate,unit end
            else
                selectedPlate=selectedPlate or plateForUnit(unit) or _G['NamePlate'..i] or _G[unit]
                selectedUnit=selectedUnit or unit
            end
        end
    end
    if selectedPlate and selectedUnit then return selectedPlate,selectedUnit end
end
local function hideExplosiveMarker()
    if markerFrame then markerFrame:Hide() end
end
function A.UpdateExplosiveMarker()
    local cfg=A.Explosive
    A.diag.explosiveEnabled=type(cfg)=='table' and cfg.enabled==true or false
    A.diag.explosiveNpcName=type(cfg)=='table' and cfg.npcName or ''
    -- Never leave a target marker active while the player is typing in chat
    -- or another edit box. If focus detection errors, fail closed.
    if type(A.IsTextInputBlocked)=='function' then
        local focusOk,blocked,reason=pcall(A.IsTextInputBlocked)
        if not focusOk or blocked then
            A.diag.explosiveUnit='input-blocked'
            A.diag.explosiveAnchor='none'
            A.diag.explosiveTargetState=not focusOk and 'input-focus-check-error' or ('input-focus-blocked:'..tostring(reason))
            hideExplosiveMarker()
            return
        end
    else
        A.diag.explosiveUnit='input-check-unavailable'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='input-focus-check-unavailable'
        hideExplosiveMarker()
        return
    end
    if type(cfg)~='table' or cfg.enabled~=true then
        A.diag.explosiveUnit='disabled'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='disabled'
        hideExplosiveMarker()
        return
    end
    if normalizedNpcName(cfg.npcName)=='' then
        A.diag.explosiveUnit='invalid-config'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='empty-npc-name'
        hideExplosiveMarker()
        return
    end
    local plate,unit=explosivePlate()
    if not plate or not unit then
        A.diag.explosiveUnit='not-found'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='no-visible-unmatched-nameplate'
        hideExplosiveMarker()
        return
    end
    if alreadySelected(unit) then
        A.diag.explosiveUnit=unit
        A.diag.explosiveTargetState='selected'
        hideExplosiveMarker()
        return
    end
    if not markerFrame then
        local r,g,b=tostring(cfg.marker or ''):match('^#(%x%x)(%x%x)(%x%x)$')
        if not r then
            A.diag.explosiveTargetState='invalid-marker-colour'
            return
        end
        markerFrame=CreateFrame('Frame',nil,UIParent)
        A.targetMarkerFrame=markerFrame -- read-only diagnostic handle; never exposed as a slash command
        markerFrame:SetFrameStrata('TOOLTIP'); markerFrame:SetFrameLevel(1010)
        markerFrame:EnableMouse(false)
        markerFrame:SetSize(18,18)
        local texture=markerFrame:CreateTexture(nil,'OVERLAY')
        texture:SetAllPoints(markerFrame)
        texture:SetColorTexture(tonumber(r,16)/255,tonumber(g,16)/255,tonumber(b,16)/255,1)
    end
    -- Marker is mouse-transparent and centred on the health bar, so Windows'
    -- left click passes through to WoW's normal secure nameplate hit target.
    local unitFrame=plate.UnitFrame
    local anchor=unitFrame and (unitFrame.healthBar or unitFrame.HealthBar
        or unitFrame.name or unitFrame.Name) or plate
    local anchorKind='plate'
    if unitFrame then
        if anchor==unitFrame.healthBar or anchor==unitFrame.HealthBar then anchorKind='healthBar'
        elseif anchor==unitFrame.name or anchor==unitFrame.Name then anchorKind='name'
        else anchorKind='unitFrame' end
    end
    local centerOk,cx,cy=pcall(anchor.GetCenter,anchor)
    if not centerOk or type(cx)~='number' or type(cy)~='number' then
        A.diag.explosiveUnit=unit
        A.diag.explosiveAnchor=anchorKind
        A.diag.explosiveTargetState='nameplate-center-unavailable'
        hideExplosiveMarker()
        return
    end
    A.diag.explosiveUnit=unit
    A.diag.explosiveAnchor=anchorKind
    A.diag.explosiveTargetState='not-selected'
    -- Keep the marker parented to UIParent rather than the protected nameplate
    -- frame. Repositioning an unprotected overlay is safe during combat lockdown.
    markerFrame:ClearAllPoints()
    markerFrame:SetPoint('CENTER',UIParent,'BOTTOMLEFT',cx,cy)
    markerFrame:Show()
end
local function update(elapsed)
    A.explosiveElapsed=(A.explosiveElapsed or 0)+elapsed
    if A.explosiveElapsed>=0.05 then
        A.explosiveElapsed=0
        local ok,why=pcall(A.UpdateExplosiveMarker)
        if not ok then A.DiagError('explosiveMarker',why); if markerFrame then markerFrame:Hide() end end
    end
    A.identityElapsed=(A.identityElapsed or 0)+elapsed
    if A.identityElapsed>=0.25 then A.identityElapsed=0; A.RefreshIdentity() end
    -- Test mode must not override the safety signal.
    local blocked,reason=A.IsTextInputBlocked()
    A.inputGuardBlocked=blocked; A.inputGuardReason=reason
    if blocked then A.elapsed=0; blockSpellSignal(reason); return end
    if A.testMode then
        paint(A.texture,{255,0,0},'spell'); paint(A.identityTexture,{0,255,255},'identity'); return
    end
    A.elapsed=(A.elapsed or 0)+elapsed
    if A.elapsed<1/60 then return end
    A.elapsed=0
    local id,source
    if A.db.enabled then id,source=A.GetHekiliRecommendation() else source='пиксель отключён' end
    local c,err
    if id then c,err=A.GetColor(id) end
    if id and not c then source=err end
    A.currentID=id; A.currentSource=source; A.currentColor=c
    paint(A.texture,c,'spell')
end
function A.SetTestMode(enabled)
    A.testMode=enabled
    if enabled then A.currentID=nil; A.currentColor=nil; A.currentSource='test mode'; A.currentIdentity=nil end
    A.DiagLog('testMode='..tostring(enabled))
    local ok,err=pcall(function() A.RefreshIdentity(); update(1) end)
    if not ok then A.DiagError('testMode',err) end
end
function A.InitPixel()
    A.frame,A.texture=makePixel('ApixPixel')
    A.identityFrame,A.identityTexture=makePixel('ApixIdentityPixel')
    if not A.GeometryValid() then A.db.identityAuto=true; A.Print('Пиксели перекрывались; включена автоматическая позиция identity.') end
    A.UpdatePixelGeometry()
    A.InstallChatFocusHooks()
    A.DiagLog('InitPixel')
    local ok,err=pcall(A.RefreshIdentity)
    if not ok then A.DiagError('initial identity',err) end
    A.frame:SetScript('OnUpdate',function(_,elapsed)
        local diag=A.diag
        diag.updates=diag.updates+1; diag.lastElapsed=elapsed
        if type(GetTime)=='function' then diag.lastUpdateTime=GetTime() end
        local success,why=pcall(update,elapsed)
        if not success then
            A.DiagError('OnUpdate',why)
            -- Fail closed: never leave an old command visible after an error.
            paint(A.texture,nil,'spell'); paint(A.identityTexture,nil,'identity')
        end
    end)
end
function A.UpdatePixelGeometry()
    local f=A.frame
    f:ClearAllPoints(); f:SetPoint('TOPLEFT',UIParent,'TOPLEFT',A.db.x,-A.db.y)
    f:SetSize(A.db.size,A.db.size); f:Show()
    local x,y=A.IdentityPosition(); local g=A.identityFrame
    g:ClearAllPoints(); g:SetPoint('TOPLEFT',UIParent,'TOPLEFT',x,-y)
    g:SetSize(A.db.identitySize,A.db.identitySize); g:Show()
    A.DiagLog('geometry: spell='..A.db.x..','..A.db.y..' size='..A.db.size..'; identity='..x..','..y..' size='..A.db.identitySize)
end
) then
        if event=='NAME_PLATE_UNIT_ADDED' then
            visibleNameplateUnits[unit]=true
        elseif event=='NAME_PLATE_UNIT_REMOVED' then
            visibleNameplateUnits[unit]=nil
        end
    end
    return A.UpdateExplosiveMarker()
end
local function update(elapsed)
    A.explosiveElapsed=(A.explosiveElapsed or 0)+elapsed
    if A.explosiveElapsed>=0.05 then
        A.explosiveElapsed=0
        local ok,why=pcall(A.UpdateExplosiveMarker)
        if not ok then A.DiagError('explosiveMarker',why); if markerFrame then markerFrame:Hide() end end
    end
    A.identityElapsed=(A.identityElapsed or 0)+elapsed
    if A.identityElapsed>=0.25 then A.identityElapsed=0; A.RefreshIdentity() end
    -- Test mode must not override the safety signal.
    local blocked,reason=A.IsTextInputBlocked()
    A.inputGuardBlocked=blocked; A.inputGuardReason=reason
    if blocked then A.elapsed=0; blockSpellSignal(reason); return end
    if A.testMode then
        paint(A.texture,{255,0,0},'spell'); paint(A.identityTexture,{0,255,255},'identity'); return
    end
    A.elapsed=(A.elapsed or 0)+elapsed
    if A.elapsed<1/60 then return end
    A.elapsed=0
    local id,source
    if A.db.enabled then id,source=A.GetHekiliRecommendation() else source='пиксель отключён' end
    local c,err
    if id then c,err=A.GetColor(id) end
    if id and not c then source=err end
    A.currentID=id; A.currentSource=source; A.currentColor=c
    paint(A.texture,c,'spell')
end
function A.SetTestMode(enabled)
    A.testMode=enabled
    if enabled then A.currentID=nil; A.currentColor=nil; A.currentSource='test mode'; A.currentIdentity=nil end
    A.DiagLog('testMode='..tostring(enabled))
    local ok,err=pcall(function() A.RefreshIdentity(); update(1) end)
    if not ok then A.DiagError('testMode',err) end
end
function A.InitPixel()
    A.frame,A.texture=makePixel('ApixPixel')
    A.identityFrame,A.identityTexture=makePixel('ApixIdentityPixel')
    if not A.GeometryValid() then A.db.identityAuto=true; A.Print('Пиксели перекрывались; включена автоматическая позиция identity.') end
    A.UpdatePixelGeometry()
    A.InstallChatFocusHooks()
    A.DiagLog('InitPixel')
    local ok,err=pcall(A.RefreshIdentity)
    if not ok then A.DiagError('initial identity',err) end
    A.frame:SetScript('OnUpdate',function(_,elapsed)
        local diag=A.diag
        diag.updates=diag.updates+1; diag.lastElapsed=elapsed
        if type(GetTime)=='function' then diag.lastUpdateTime=GetTime() end
        local success,why=pcall(update,elapsed)
        if not success then
            A.DiagError('OnUpdate',why)
            -- Fail closed: never leave an old command visible after an error.
            paint(A.texture,nil,'spell'); paint(A.identityTexture,nil,'identity')
        end
    end)
end
function A.UpdatePixelGeometry()
    local f=A.frame
    f:ClearAllPoints(); f:SetPoint('TOPLEFT',UIParent,'TOPLEFT',A.db.x,-A.db.y)
    f:SetSize(A.db.size,A.db.size); f:Show()
    local x,y=A.IdentityPosition(); local g=A.identityFrame
    g:ClearAllPoints(); g:SetPoint('TOPLEFT',UIParent,'TOPLEFT',x,-y)
    g:SetSize(A.db.identitySize,A.db.identitySize); g:Show()
    A.DiagLog('geometry: spell='..A.db.x..','..A.db.y..' size='..A.db.size..'; identity='..x..','..y..' size='..A.db.identitySize)
end
) then return unit end
    return nil
end
local function alreadySelected(unit)
    if type(UnitIsUnit)~='function' then return false end
    local ok,selected=pcall(UnitIsUnit,'target',unit)
    return ok and selected==true
end
local function explosivePlate()
    local cfg=A.Explosive
    if type(cfg)~='table' or cfg.enabled~=true then return nil end
    local selectedPlate,selectedUnit
    -- Prefer the actual visible list and skip already-selected duplicates.
    if type(C_NamePlate)=='table' and type(C_NamePlate.GetNamePlates)=='function' then
        local ok,plates=pcall(C_NamePlate.GetNamePlates)
        if ok and type(plates)=='table' then
            for _,plate in pairs(plates) do
                local unit=plate and (plate.unitToken or (plate.UnitFrame and plate.UnitFrame.unit))
                if isExplosiveUnit(unit,cfg) then
                    if not alreadySelected(unit) then return plate,unit end
                    selectedPlate,selectedUnit=plate,unit
                end
            end
        end
    end
    -- Compatibility fallback for recycled/high nameplate tokens.
    for i=1,40 do
        local unit='nameplate'..i
        if isExplosiveUnit(unit,cfg) then
            if not alreadySelected(unit) then
                local plate=plateForUnit(unit) or _G['NamePlate'..i] or _G[unit]
                if plate then return plate,unit end
            else
                selectedPlate=selectedPlate or plateForUnit(unit) or _G['NamePlate'..i] or _G[unit]
                selectedUnit=selectedUnit or unit
            end
        end
    end
    if selectedPlate and selectedUnit then return selectedPlate,selectedUnit end
end
local function hideExplosiveMarker()
    if markerFrame then markerFrame:Hide() end
end
function A.UpdateExplosiveMarker()
    local cfg=A.Explosive
    A.diag.explosiveEnabled=type(cfg)=='table' and cfg.enabled==true or false
    A.diag.explosiveNpcName=type(cfg)=='table' and cfg.npcName or ''
    -- Never leave a target marker active while the player is typing in chat
    -- or another edit box. If focus detection errors, fail closed.
    if type(A.IsTextInputBlocked)=='function' then
        local focusOk,blocked,reason=pcall(A.IsTextInputBlocked)
        if not focusOk or blocked then
            A.diag.explosiveUnit='input-blocked'
            A.diag.explosiveAnchor='none'
            A.diag.explosiveTargetState=not focusOk and 'input-focus-check-error' or ('input-focus-blocked:'..tostring(reason))
            hideExplosiveMarker()
            return
        end
    else
        A.diag.explosiveUnit='input-check-unavailable'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='input-focus-check-unavailable'
        hideExplosiveMarker()
        return
    end
    if type(cfg)~='table' or cfg.enabled~=true then
        A.diag.explosiveUnit='disabled'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='disabled'
        hideExplosiveMarker()
        return
    end
    if normalizedNpcName(cfg.npcName)=='' then
        A.diag.explosiveUnit='invalid-config'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='empty-npc-name'
        hideExplosiveMarker()
        return
    end
    local plate,unit=explosivePlate()
    if not plate or not unit then
        A.diag.explosiveUnit='not-found'
        A.diag.explosiveAnchor='none'
        A.diag.explosiveTargetState='no-visible-unmatched-nameplate'
        hideExplosiveMarker()
        return
    end
    if alreadySelected(unit) then
        A.diag.explosiveUnit=unit
        A.diag.explosiveTargetState='selected'
        hideExplosiveMarker()
        return
    end
    if not markerFrame then
        local r,g,b=tostring(cfg.marker or ''):match('^#(%x%x)(%x%x)(%x%x)$')
        if not r then
            A.diag.explosiveTargetState='invalid-marker-colour'
            return
        end
        markerFrame=CreateFrame('Frame',nil,UIParent)
        A.targetMarkerFrame=markerFrame -- read-only diagnostic handle; never exposed as a slash command
        markerFrame:SetFrameStrata('TOOLTIP'); markerFrame:SetFrameLevel(1010)
        markerFrame:EnableMouse(false)
        markerFrame:SetSize(18,18)
        local texture=markerFrame:CreateTexture(nil,'OVERLAY')
        texture:SetAllPoints(markerFrame)
        texture:SetColorTexture(tonumber(r,16)/255,tonumber(g,16)/255,tonumber(b,16)/255,1)
    end
    -- Marker is mouse-transparent and centred on the health bar, so Windows'
    -- left click passes through to WoW's normal secure nameplate hit target.
    local unitFrame=plate.UnitFrame
    local anchor=unitFrame and (unitFrame.healthBar or unitFrame.HealthBar
        or unitFrame.name or unitFrame.Name) or plate
    local anchorKind='plate'
    if unitFrame then
        if anchor==unitFrame.healthBar or anchor==unitFrame.HealthBar then anchorKind='healthBar'
        elseif anchor==unitFrame.name or anchor==unitFrame.Name then anchorKind='name'
        else anchorKind='unitFrame' end
    end
    local centerOk,cx,cy=pcall(anchor.GetCenter,anchor)
    if not centerOk or type(cx)~='number' or type(cy)~='number' then
        A.diag.explosiveUnit=unit
        A.diag.explosiveAnchor=anchorKind
        A.diag.explosiveTargetState='nameplate-center-unavailable'
        hideExplosiveMarker()
        return
    end
    A.diag.explosiveUnit=unit
    A.diag.explosiveAnchor=anchorKind
    A.diag.explosiveTargetState='not-selected'
    -- Keep the marker parented to UIParent rather than the protected nameplate
    -- frame. Repositioning an unprotected overlay is safe during combat lockdown.
    markerFrame:ClearAllPoints()
    markerFrame:SetPoint('CENTER',UIParent,'BOTTOMLEFT',cx,cy)
    markerFrame:Show()
end
local function update(elapsed)
    A.explosiveElapsed=(A.explosiveElapsed or 0)+elapsed
    if A.explosiveElapsed>=0.05 then
        A.explosiveElapsed=0
        local ok,why=pcall(A.UpdateExplosiveMarker)
        if not ok then A.DiagError('explosiveMarker',why); if markerFrame then markerFrame:Hide() end end
    end
    A.identityElapsed=(A.identityElapsed or 0)+elapsed
    if A.identityElapsed>=0.25 then A.identityElapsed=0; A.RefreshIdentity() end
    -- Test mode must not override the safety signal.
    local blocked,reason=A.IsTextInputBlocked()
    A.inputGuardBlocked=blocked; A.inputGuardReason=reason
    if blocked then A.elapsed=0; blockSpellSignal(reason); return end
    if A.testMode then
        paint(A.texture,{255,0,0},'spell'); paint(A.identityTexture,{0,255,255},'identity'); return
    end
    A.elapsed=(A.elapsed or 0)+elapsed
    if A.elapsed<1/60 then return end
    A.elapsed=0
    local id,source
    if A.db.enabled then id,source=A.GetHekiliRecommendation() else source='пиксель отключён' end
    local c,err
    if id then c,err=A.GetColor(id) end
    if id and not c then source=err end
    A.currentID=id; A.currentSource=source; A.currentColor=c
    paint(A.texture,c,'spell')
end
function A.SetTestMode(enabled)
    A.testMode=enabled
    if enabled then A.currentID=nil; A.currentColor=nil; A.currentSource='test mode'; A.currentIdentity=nil end
    A.DiagLog('testMode='..tostring(enabled))
    local ok,err=pcall(function() A.RefreshIdentity(); update(1) end)
    if not ok then A.DiagError('testMode',err) end
end
function A.InitPixel()
    A.frame,A.texture=makePixel('ApixPixel')
    A.identityFrame,A.identityTexture=makePixel('ApixIdentityPixel')
    if not A.GeometryValid() then A.db.identityAuto=true; A.Print('Пиксели перекрывались; включена автоматическая позиция identity.') end
    A.UpdatePixelGeometry()
    A.InstallChatFocusHooks()
    A.DiagLog('InitPixel')
    local ok,err=pcall(A.RefreshIdentity)
    if not ok then A.DiagError('initial identity',err) end
    A.frame:SetScript('OnUpdate',function(_,elapsed)
        local diag=A.diag
        diag.updates=diag.updates+1; diag.lastElapsed=elapsed
        if type(GetTime)=='function' then diag.lastUpdateTime=GetTime() end
        local success,why=pcall(update,elapsed)
        if not success then
            A.DiagError('OnUpdate',why)
            -- Fail closed: never leave an old command visible after an error.
            paint(A.texture,nil,'spell'); paint(A.identityTexture,nil,'identity')
        end
    end)
end
function A.UpdatePixelGeometry()
    local f=A.frame
    f:ClearAllPoints(); f:SetPoint('TOPLEFT',UIParent,'TOPLEFT',A.db.x,-A.db.y)
    f:SetSize(A.db.size,A.db.size); f:Show()
    local x,y=A.IdentityPosition(); local g=A.identityFrame
    g:ClearAllPoints(); g:SetPoint('TOPLEFT',UIParent,'TOPLEFT',x,-y)
    g:SetSize(A.db.identitySize,A.db.identitySize); g:Show()
    A.DiagLog('geometry: spell='..A.db.x..','..A.db.y..' size='..A.db.size..'; identity='..x..','..y..' size='..A.db.identitySize)
end
