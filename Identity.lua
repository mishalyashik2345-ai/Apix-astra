local _, A = ...
local function component(s) return #s..':'..s end
local function keyFor(d)
    return component(d.name)..component(d.realm)..component(d.class)..':'..d.specID
end
local function hash(key)
    -- Byte-based, deterministic 24-bit value; not a reversible identity.
    local n=5381
    for i=1,#key do n=(n*33+string.byte(key,i))%16777216 end
    if n==0 then n=65793 end
    return n
end
local function toColor(n)
    return { math.floor(n/65536)%256, math.floor(n/256)%256, n%256 }
end
local function parseHex(hex)
    if type(hex)~='string' or not hex:match('^#%x%x%x%x%x%x$') then return nil end
    return { tonumber(hex:sub(2,3),16), tonumber(hex:sub(4,5),16), tonumber(hex:sub(6,7),16) }
end
-- The desktop matches identity colours with an independent per-channel
-- tolerance of 10, so two colours within 20 per channel cannot be told apart
-- from a reading. Keep every identity colour strictly farther than that from
-- all other identity colours, from black, and (for new colours) from all
-- spell colours, so two characters can never produce an "identity" conflict.
local function identityConflicts(c, key, avoidSpells)
    if not A.IsColor(c) then return true end
    if A.ColorsConflict(c, {0,0,0}, 10) then return true end
    for other, hex in pairs(A.db.identities) do
        if other~=key then
            local o=parseHex(hex)
            if o and A.ColorsConflict(c, o, 10) then return true end
        end
    end
    if avoidSpells then
        for _, v in pairs(A.db.colors) do
            if A.IsColor(v) and A.ColorsConflict(c, v, 10) then return true end
        end
    end
    return false
end
local function freeColor(key, avoidSpells)
    local n=hash(key)
    -- Prime step probes the whole 24-bit space deterministically, so the same
    -- character always ends up with the same colour once saved.
    for _=1,4096 do
        n=(n+104729)%16777216
        local c=toColor(n)
        if not identityConflicts(c, key, avoidSpells) then return c end
    end
    return nil
end
function A.GetIdentity()
    if type(UnitName)~='function' or type(GetRealmName)~='function' or type(UnitClass)~='function' or type(GetSpecialization)~='function' or type(GetSpecializationInfo)~='function' then
        return nil,'API персонажа или специализации недоступно'
    end
    local name,realm=UnitName('player')
    realm=(type(realm)=='string' and realm~='' and realm) or GetRealmName()
    local className,class=UnitClass('player')
    local idx=GetSpecialization()
    local specID,specName
    if idx then specID,specName=GetSpecializationInfo(idx) end
    if type(name)~='string' or name=='' or type(realm)~='string' or realm=='' or type(class)~='string' or class=='' or not A.ValidID(specID) then
        return nil,'персонаж/мир/класс/специализация ещё недоступны'
    end
    local d={name=name,realm=realm,class=class,className=className or class,specID=specID,specName=specName or tostring(specID)}
    local key=keyFor(d)
    local saved=A.db.identities[key]
    local c
    if saved~=nil then
        c=parseHex(saved)
        if not c then return nil,'некорректный сохранённый цвет identity' end
        if identityConflicts(c, key, false) then
            -- The stored colour now collides with another character's identity
            -- (or is black): derive a fresh free colour instead of failing.
            c=freeColor(key, true)
            if not c then return nil,'нет свободного цвета identity; освободите цвета /apix colors rebuild CONFIRM' end
            A.db.identities[key]=A.Hex(c)
            A.Print('Цвет identity заменён: он совпадал с цветом другого персонажа. Повторите /apix export для этого персонажа.')
        end
    else
        c=freeColor(key, true)
        if not c then return nil,'нет свободного цвета identity; освободите цвета /apix colors rebuild CONFIRM' end
        A.db.identities[key]=A.Hex(c)
    end
    d.color=c; d.key=key
    return d
end
function A.SetIdentityColor(hex)
    local d,why=A.GetIdentity()
    -- In case the generated color itself collided, obtain the key without relying on it.
    if not d then
        if type(UnitName)~='function' or type(GetRealmName)~='function' or type(UnitClass)~='function' or type(GetSpecialization)~='function' or type(GetSpecializationInfo)~='function' then return false,why end
        local name,realm=UnitName('player'); realm=(realm and realm~='' and realm) or GetRealmName()
        local _,class=UnitClass('player'); local idx=GetSpecialization(); local id=idx and GetSpecializationInfo(idx)
        if type(name)~='string' or type(realm)~='string' or type(class)~='string' or not A.ValidID(id) then return false,why end
        d={name=name,realm=realm,class=class,specID=id}; d.key=keyFor(d)
    end
    if type(hex)~='string' or not hex:match('^#%x%x%x%x%x%x$') then return false,'Ожидается #RRGGBB.' end
    local c=parseHex(hex)
    if not c then return false,'Ожидается #RRGGBB.' end
    if A.ColorsConflict(c,{0,0,0},10) then return false,'Чёрный и близкие к нему цвета зарезервированы.' end
    if identityConflicts(c, d.key, true) then return false,'Этот цвет слишком близок к цвету другого персонажа/спека или к цвету способности. Выберите другой.' end
    A.db.identities[d.key]=A.Hex(c); return true
end
function A.IdentityJSON(d)
    if not d then return 'null' end
    return '{"name":'..A.Quote(d.name)..',"realm":'..A.Quote(d.realm)..',"class":'..A.Quote(d.class)..',"className":'..A.Quote(d.className)..',"specID":'..d.specID..',"specName":'..A.Quote(d.specName)..',"color":'..A.Quote(A.Hex(d.color))..'}'
end
