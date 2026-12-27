"""Static XAML/code contract checks. This does not run WPF or Windows APIs."""
from pathlib import Path
import re
import xml.etree.ElementTree as ET

root=Path(__file__).resolve().parent
window=root/'MainWindow.xaml'
code=(root/'MainWindow.xaml.cs').read_text(encoding='utf-8')
native=(root/'Native.cs').read_text(encoding='utf-8')
addon=(root/'PixelRenderer.lua').read_text(encoding='utf-8')
target_config=(root/'TargetConfig.lua').read_text(encoding='utf-8')
config=(root/'Config.lua').read_text(encoding='utf-8')
raw=window.read_text(encoding='utf-8')
xaml=ET.parse(window).getroot()
x='{http://schemas.microsoft.com/winfx/2006/xaml}'
ns='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'
by_name={e.attrib[x+'Name']:e for e in xaml.iter() if x+'Name' in e.attrib}

# Window geometry stays fixed.
assert xaml.attrib['Width']=='1040' and xaml.attrib['Height']=='740'
assert xaml.attrib.get('MinWidth')=='820' and xaml.attrib.get('MinHeight')=='610'

# Navigation and pages: six pages, no accounts/login surface anywhere.
for name in ('OverviewPage','ProfilesPage','TargetSelectionPage','SettingsPage','ActionsPage','JournalPage',
             'NavOverview','NavProfiles','NavTargets','NavSettings','NavActions','NavJournal',
             'PageTitle','PageSubtitle','ProfileList','ProfileCountOverview',
             'ActionCountOverview','RecentLogText'):
    assert name in by_name,name
for name in ('AccountsPage','NavAccounts','AccountPicker','AccountName','AccountUser',
             'AccountPassword','AccountRealm','AccountExecutable','AccountSaveStatus',
             'AccountStatus','TrainingStatus','AutoReconnectBox','SelectLastCharacterBox',
             'ResumeAfterReconnectBox'):
    assert name not in by_name,name
assert 'Tag="accounts"' not in raw

assert by_name['OverviewPage'].attrib.get('Visibility','Visible')=='Visible'
for name in ('ProfilesPage','TargetSelectionPage','SettingsPage','ActionsPage','JournalPage'):
    assert by_name[name].attrib.get('Visibility')=='Collapsed',name
assert 'pages[i].Visibility=i==selected?Visibility.Visible:Visibility.Collapsed' in code
assert 'FrameworkElement[] pages=[OverviewPage,ProfilesPage,TargetSelectionPage,SettingsPage,ActionsPage,JournalPage]' in code

# Every Click handler must resolve in MainWindow.xaml.cs alone (LoginUI.cs is gone).
assert not (root/'LoginUI.cs').exists()
for removed in ('LoginProfiles.cs','LoginCalibrationWindow.cs','WindowsSecrets.cs',
                'CalibrationGeometry.cs','ScreenScaling.cs','ReconnectPolicy.cs'):
    assert not (root/removed).exists(),removed
for button in xaml.iter(ns+'Button'):
    handler=button.attrib.get('Click')
    if handler:
        assert re.search(r'\b'+re.escape(handler)+r'\s*\(',code),handler
for banned in ('StartAccountLogin_Click','CancelAccountLogin_Click','TrainLogin_Click',
               'TrainRealm_Click','TrainCharacter_Click','SaveReconnectSettings_Click',
               'NewAccount_Click','DeleteAccount_Click','SaveAccount_Click','BrowseWow_Click',
               'AccountPicker_SelectionChanged'):
    assert banned not in raw and banned not in code,banned

# Auto-login / screen-training / reconnect stack fully removed from the shell.
for banned in ('_loginCts','_loginBusy','LoadLoginAccounts','ApplyReconnectSettings',
               'StopOrReconnect','RunReconnectAsync','EnterLastCharacterAsync',
               'WindowsSecrets','DPAPI','Автовход','Обучить экран','переподключени'):
    assert banned not in code,banned
assert 'Disarm("Аварийная остановка Ctrl+F12")' in code
assert 'if(_runningProfile is null) { Disarm(' in code

# Assets live in the repository root and are referenced without an Assets/ folder.
for asset in ('apix.ico','apix.png','hero.jpg'):
    assert (root/asset).is_file(),asset
assert 'component/Assets/' not in raw
assert 'pack://application:,,,/Apix.App;component/hero.jpg' in raw
assert 'pack://application:,,,/Apix.App;component/apix.png' in raw
assert xaml.attrib['Icon']=='pack://application:,,,/Apix.App;component/apix.ico'

# Journal: single copy button, real clipboard copy.
log=by_name['LogText']
assert log.tag==ns+'TextBox' and log.attrib['IsReadOnly']=='True'
assert log.attrib['TextWrapping']=='Wrap' and log.attrib['VerticalScrollBarVisibility']=='Auto'
buttons=[e for e in xaml.iter(ns+'Button') if e.attrib.get('Click')=='CopyLog_Click']
assert len(buttons)==1 and 'Clipboard.SetText(LogText.Text)' in code

# Core runtime wiring.
for name in ('StartButton','TestButton','ToggleHotkeyBox','StateLabel','ProfileLabel',
             'WindowStatusLabel','TriggerGrid','ModeBadge','InstallStatusLabel',
             'HotkeyLabel','ProfileCountLabel','ProfileEmptyLabel',
             'ApplyHotkeyButton','ClearHotkeyButton','RecentLogText','LogCopyStatus'):
    assert name in by_name,name
assert len([e for e in xaml.iter(ns+'Button') if e.attrib.get('Click')=='InstallAddon_Click'])==1
assert len([e for e in xaml.iter(ns+'Button') if e.attrib.get('Click')=='ChooseAddonFolder_Click'])==1
assert 'AddonInstaller.Install(root,ReadBundledAddon())' in code
assert 'TargetConfig.lua' in (root/'Apix.toc').read_text(encoding='utf-8')
assert 'TargetConfig.lua' in (root/'AddonInstaller.cs').read_text(encoding='utf-8')
assert 'WindowBox' not in by_name and 'OptionsPanel' not in by_name
assert 'ProfileStartup.Decide(_profile is not null,_profiles.Count,_profileErrors.Count>0)' in code
assert 'if(_profile is null) ReloadProfiles()' in code
assert 'Profile? p=null;' in code and 'if(startup==ProfileStartChoice.UseCurrent)' in code
assert '_autoLocate=true; _tolerance=_profileTolerance; _areaSize=_profileArea;' in code
assert 'private async void BeginCalibration(GameWindow game,Profile? profile' in code
assert 'ApplyStoredProfile(found,false); _runningProfile=found.Profile;' in code
assert 'if(_tolerance!=tolerance || _areaSize!=area)' in code
assert 'FixedIntervalMs=5' in code
assert 'ProfileLocator.FindSelected(image,profiles,selectedKey,tolerance,area)' in code

# Style contract: the premium shell keeps the shared resource keys.
for key in ('Panel','AccentButton','StopButton','NavButton','NavActive','Caption',
            'SectionTitle','Muted','PanelBrush','BorderBrushDark'):
    assert 'x:Key="'+key+'"' in raw,key
assert 'Style="{StaticResource StopButton}"' in raw

# Profile selection: auto-select never blocked by library errors; manual pin only via «Выбрать».
assert 'ChooseProfile_Click' in code and 'AutomaticProfile_Click' in code
assert 'if(_manualProfileKey is not null || _armed || _passiveScanBusy' in code
assert '_manualProfileKey=key;' in code
assert '_manualProfileKey=_profile.Identity' not in code
assert '_manualProfileKey=loaded.' not in code
assert 'Библиотека содержит ошибки; автоматический выбор заблокирован' not in code
assert '_profileErrors.Count>0 || _selectedWindow' not in code
assert any(e.attrib.get('Click')=='ChooseProfile_Click' for e in xaml.iter(ns+'Button'))
assert any(e.attrib.get('Click')=='AutomaticProfile_Click' for e in xaml.iter(ns+'Button'))

# Version badges.
assert 'APIX 0.13.0' in raw
assert 'Аддон Apix 0.7.0' in raw

# Dedicated NPC target selection page writes the exact name into the installed addon.
assert 'x:Name="NavTargets"' in raw and 'Tag="targets"' in raw
assert 'x:Name="TargetSelectionPage"' in raw
assert 'x:Name="ExplosiveTargetEnabledBox"' in raw and 'TargetSwitch' in raw
assert 'Checked="TargetEnabled_Changed"' in raw and 'Unchecked="TargetEnabled_Changed"' in raw
assert re.search(r'TargetEnabled_Changed\s*\(',code)
assert 'x:Name="ExplosiveNpcNameBox"' in raw and 'MaxLength="100"' in raw
assert 'SaveTargetConfig_Click' in raw and 'AddonInstaller.WriteTargetConfig' in code
assert 'TargetConfigWriter.NormalizeNpcName' in code
assert 'ExplosiveTargetEnabledBox.IsChecked==true' in code
assert 'FrameworkElement[] pages=[OverviewPage,ProfilesPage,TargetSelectionPage,SettingsPage,ActionsPage,JournalPage]' in code
assert 'ExplosiveTargeting.Find' in code and 'Native.ClickClientAsync' in code
assert 'ExplosiveTargeting.ConflictsWith' in code
assert 'ExplosiveScanIntervalMs=50' in code and 'ExplosiveClickCooldownMs=150' in code
assert 'ClickClientAsync' in code and 'Task.Delay(40,cancellationToken)' in native
assert 'unitFrame.healthBar or unitFrame.HealthBar' in addon
assert 'A.diag.explosiveTargetState' in addon
assert 'A.IsTextInputBlocked' in addon and 'input-focus-check-unavailable' in addon
assert 'markerFrame:SetPoint(\'CENTER\',UIParent,\'BOTTOMLEFT\',cx,cy)' in addon
assert 'name==wanted or name:lower()==wanted:lower()' in addon
assert "name:find(wanted" not in addon
assert 'ApixTargetConfig =' in target_config
assert 'ApixTargetConfig' in config and 'npcName=type(targetConfig.npcName)' in config

# Game folder gate: first-run prompt, persisted path, addon version from the
# single RequiredVersion source; start is blocked until the setup is valid.
assert 'AddonInstaller.CheckInstalled' in code
assert 'AddonInstaller.RequiredVersion' in code
assert 'ValidateGameInstallation(true)' in code
assert 'EnsureGameReady(out string setupProblem)' in code
assert 'SaveGameRoot(' in code and 'ReadSavedGameRoot(' in code

print('PASS: navigation/pages, target config wiring, exact NPC matching, addon install preservation, handler resolution and existing profile/input contracts (static only; Windows/WPF not tested).')
