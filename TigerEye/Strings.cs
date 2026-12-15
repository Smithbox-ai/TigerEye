using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TigerEye;

/// <summary>Local UI strings keyed by the Russian template. Unsupported cultures use English.</summary>
internal static class Strings
{
    internal static readonly string[] Codes = ["ru", "en", "es", "de", "fr", "pt", "zh", "ja"];
    internal static readonly string[] Names = ["Русский", "English", "Español", "Deutsch", "Français", "Português", "简体中文", "日本語"];
    private static int _column;
    internal static string Code => Codes[_column];

    internal static void SetLanguage(string code)
    {
        if (string.IsNullOrEmpty(code) || code == "system") code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _column = Array.IndexOf(Codes, code);
        if (_column < 0) _column = 1;
    }

    internal static string T(string russianTemplate, params object[] args)
    {
        string template = _column > 0 && Translations.TryGetValue(russianTemplate, out var variants)
            ? variants[_column - 1] : russianTemplate;
        return args.Length == 0 ? template : string.Format(CultureInfo.GetCultureInfo(Code), template, args);
    }

    /// <summary>Check every locale column and all indexed placeholders, including repeated arguments.</summary>
    internal static void Verify()
    {
        static IEnumerable<string> Slots(string text)
        {
            _ = CompositeFormat.Parse(text);
            return Regex.Matches(text, @"\{[0-9]+\}").Select(m => m.Value).Order();
        }
        if (Codes.Length != Names.Length || Codes.Distinct().Count() != Codes.Length)
            throw new InvalidOperationException("Language selector does not match the catalog.");
        foreach (var (key, variants) in Translations)
        {
            if (variants.Length != Codes.Length - 1 ||
                variants.Any(value => string.IsNullOrWhiteSpace(value) || !Slots(value).SequenceEqual(Slots(key))))
                throw new InvalidOperationException($"Incomplete translation for {key}.");
        }
    }

    // Column order after Russian follows Codes: en, es, de, fr, pt, zh-Hans, ja.
    private static readonly Dictionary<string, string[]> Translations = new(StringComparer.Ordinal)
    {
        ["По _умолчанию"] = ["_Defaults", "_Restablecer", "_Standardwerte", "Par _défaut", "_Padrões", "恢复默认值", "初期設定に戻す"],
        ["Вернуть стандартные настройки всех вкладок, сохранив язык и автозапуск."] = ["Reset all tabs and keep the language and startup setting.", "Restablece todas las pestañas y conserva el idioma y el inicio automático.", "Alle Tabs zurücksetzen. Sprache und Autostart bleiben erhalten.", "Rétablir tous les onglets en conservant la langue et le démarrage automatique.", "Restaurar todas as abas, mantendo o idioma e a inicialização automática.", "重置所有选项卡，保留语言和自动启动设置。", "言語と自動起動の設定を維持し、すべてのタブを初期設定に戻します。"],
        ["Стандартные значения подставлены. Нажми «Сохранить» для применения или Esc для отмены."] = ["Defaults loaded. Choose Save to apply or press Esc to cancel.", "Valores predeterminados cargados. Pulsa Guardar para aplicarlos o Esc para cancelar.", "Standardwerte geladen. Mit Speichern übernehmen oder mit Esc abbrechen.", "Valeurs par défaut chargées. Enregistrez pour appliquer ou appuyez sur Échap pour annuler.", "Valores padrão carregados. Clique em Salvar para aplicar ou pressione Esc para cancelar.", "已填入默认值。点击保存以应用，或按 Esc 取消。", "初期値を読み込みました。保存で適用、Esc でキャンセルします。"],
        ["Свернуть"] = ["Minimize", "Minimizar", "Minimieren", "Réduire", "Minimizar", "最小化", "最小化"],
        ["Развернуть"] = ["Maximize", "Maximizar", "Maximieren", "Agrandir", "Maximizar", "最大化", "最大化"],
        ["Восстановить"] = ["Restore", "Restaurar", "Wiederherstellen", "Restaurer", "Restaurar", "还原", "元に戻す"],
        ["Закрыть в трей"] = ["Hide in the system tray", "Ocultar en la bandeja del sistema", "Im Infobereich ausblenden", "Masquer dans la zone de notification", "Ocultar na bandeja do sistema", "隐藏到系统托盘", "タスクトレイに格納"],
        ["Меню значка в трее"] = ["Tray icon menu", "Menú de la bandeja", "Infobereichsmenü", "Menu de la zone de notification", "Menu da bandeja", "托盘图标菜单", "トレイアイコンのメニュー"],
        ["Язык системы"] = ["System language", "Idioma del sistema", "Systemsprache", "Langue du système", "Idioma do sistema", "系统语言", "システムの言語"],
        ["Язык · сохраняется сразу"] = ["Language · saved immediately", "Idioma · se guarda al instante", "Sprache · wird sofort gespeichert", "Langue · enregistrée immédiatement", "Idioma · salvo imediatamente", "语言 · 立即保存", "言語 · すぐに保存されます"],
        ["Расписание отдыха"] = ["Break schedule", "Horario de pausas", "Pausenplan", "Rythme des pauses", "Horários de pausa", "休息计划", "休憩スケジュール"],
        ["Автор программы — {0}"] = ["Program author — {0}", "Autor del programa — {0}", "Programmautor — {0}", "Auteur du programme — {0}", "Autor do programa — {0}", "程序作者 — {0}", "開発者 — {0}"],
        ["Перерывы"] = ["Breaks", "Pausas", "Pausen", "Pauses", "Pausas", "休息", "休憩"],
        ["График и оформление"] = ["Hours and appearance", "Horario y aspecto", "Zeiten und Darstellung", "Horaires et apparence", "Horário e aparência", "时段和外观", "時間帯と外観"],
        ["Только в рабочие часы"] = ["Only during work hours", "Solo en horario laboral", "Nur während der Arbeitszeit", "Uniquement aux heures de travail", "Só durante o expediente", "仅在工作时间内", "勤務時間内のみ"],
        ["День недели"] = ["Day", "Día", "Wochentag", "Jour", "Dia", "星期", "曜日"],
        ["Начало"] = ["Start", "Inicio", "Beginn", "Début", "Início", "开始", "開始"],
        ["Конец"] = ["End", "Fin", "Ende", "Fin", "Fim", "结束", "終了"],
        ["Местное время, 24 часа. Для ночной смены укажи конец раньше начала."] = ["Use local time on a 24-hour clock. For overnight shifts, enter an end time earlier than the start.", "Usa la hora local en formato de 24 horas. En turnos nocturnos, indica una hora de fin anterior a la de inicio.", "Ortszeit im 24-Stunden-Format. Für Nachtschichten eine frühere Endzeit als die Startzeit eingeben.", "Heure locale au format 24 h. Pour une nuit de travail, indiquez une heure de fin antérieure à celle du début.", "Use a hora local no formato de 24 horas. Para turnos noturnos, informe um horário de fim anterior ao início.", "使用当地时间（24 小时制）。跨夜班次的结束时间应早于开始时间。", "現地時間を24時間制で入力してください。夜勤の場合は終了時刻を開始時刻より早く設定します。"],
        ["Выбери хотя бы один рабочий день."] = ["Select at least one workday.", "Elige al menos un día laborable.", "Wähle mindestens einen Arbeitstag.", "Choisissez au moins un jour de travail.", "Escolha pelo menos um dia de trabalho.", "请至少选择一个工作日。", "勤務日を1日以上選択してください。"],
        ["{0}. Введи время в формате 09:00."] = ["{0}. Enter a time such as 09:00.", "{0}. Introduce una hora como 09:00.", "{0}. Gib eine Uhrzeit wie 09:00 ein.", "{0}. Saisissez une heure au format 09:00.", "{0}. Insira uma hora no formato 09:00.", "{0}。请按 09:00 的格式输入时间。", "{0}。09:00 の形式で時刻を入力してください。"],
        ["{0}. Начало и конец смены должны отличаться."] = ["{0}. Start and end times must be different.", "{0}. Las horas de inicio y fin deben ser distintas.", "{0}. Beginn und Ende müssen sich unterscheiden.", "{0}. Les heures de début et de fin doivent être différentes.", "{0}. Os horários de início e fim devem ser diferentes.", "{0}。开始和结束时间不能相同。", "{0}。開始と終了に異なる時刻を入力してください。"],
        ["Засчитывать короткое бездействие"] = ["Count brief inactivity as a short break", "Contar la inactividad breve como pausa", "Kurze Inaktivität als Pause zählen", "Compter les courtes périodes d’inactivité", "Contar inatividade breve como pausa", "将短暂无操作计为短休息", "短い無操作時間を小休憩に含める"],
        ["До общего порога бездействия сбрасывается только короткий таймер."] = ["Only the short timer resets until the main idle threshold is reached.", "Solo se reinicia el temporizador breve hasta alcanzar el umbral general de inactividad.", "Bis zur allgemeinen Inaktivitätsschwelle startet nur der Timer für kurze Pausen neu.", "Seul le minuteur de pause courte redémarre avant le seuil général d’inactivité.", "Só o timer de pausa curta reinicia antes de atingir o limite geral de inatividade.", "达到常规空闲阈值前，仅重置短休息计时器。", "通常の無操作時間のしきい値に達するまでは、小休憩のタイマーのみリセットされます。"],
        ["Порог, с (5–600)"] = ["Threshold, sec (5–600)", "Umbral, s (5–600)", "Schwelle, Sek. (5–600)", "Seuil, s (5–600)", "Limite, s (5–600)", "阈值，秒 (5–600)", "しきい値、秒 (5–600)"],
        ["Положение предупреждения"] = ["Warning position", "Posición del aviso", "Position der Vorwarnung", "Position de l’alerte", "Posição do aviso", "提醒位置", "事前通知の位置"],
        ["Свободный угол"] = ["Free corner", "Esquina libre", "Freie Ecke", "Coin libre", "Canto livre", "空闲角落", "空いている隅"],
        ["Сверху по центру"] = ["Top center", "Arriba, en el centro", "Oben mittig", "En haut au centre", "No topo, ao centro", "顶部居中", "上部中央"],
        ["По центру экрана"] = ["Screen center", "Centro de la pantalla", "Bildschirmmitte", "Centre de l’écran", "Centro da tela", "屏幕中央", "画面中央"],
        ["Отсрочка, мин (1–60)"] = ["Snooze, min (1–60)", "Aplazar, min (1–60)", "Aufschub, Min. (1–60)", "Report, min (1–60)", "Adiar, min (1–60)", "推迟，分钟 (1–60)", "延期、分 (1–60)"],
        ["Отсрочка"] = ["Snooze", "Aplazamiento", "Aufschub", "Report", "Adiamento", "推迟", "延期"],
        ["Отсрочка, мин"] = ["Snooze, min", "Aplazar, min", "Aufschub, Min.", "Report, min", "Adiar, min", "推迟，分钟", "延期（分）"],
        ["Короткий"] = ["Short break", "Pausa corta", "Kurze Pause", "Pause courte", "Pausa curta", "短休息", "短い休憩"],
        ["До старта"] = ["Before start", "Antes de iniciar", "Vor Beginn", "Avant le début", "Antes de iniciar", "开始前", "開始前"],
        ["Большой"] = ["Long break", "Pausa larga", "Lange Pause", "Pause longue", "Pausa longa", "长休息", "長い休憩"],
        ["Значок в трее"] = ["Tray icon", "Icono de la bandeja", "Symbol im Infobereich", "Icône de la zone de notification", "Ícone da bandeja", "托盘图标", "トレイアイコン"],
        ["Тигр и лотос"] = ["Tiger & lotus", "Tigre y loto", "Tiger & Lotus", "Tigre et lotus", "Tigre e lótus", "虎与莲花", "虎と蓮"],
        ["Лотос и горы"] = ["Peaks & lotus", "Picos y loto", "Berg & Lotus", "Pic et lotus", "Picos e lótus", "莲花与山", "蓮と山"],
        ["Закат"] = ["Sunset", "Atardecer", "Abendrot", "Crépuscule", "Pôr do sol", "日落", "夕暮れ"],
        ["Дзен"] = ["Zen", "Zen", "Zen", "Zen", "Zen", "禅意", "禅"],
        ["Тигр"] = ["Tiger", "Tigre", "Tiger", "Tigre", "Tigre", "白虎", "虎"],
        ["Горы"] = ["Peaks", "Picos", "Berge", "Monts", "Picos", "山峰", "山"],
        ["Чай"] = ["Tea", "Té", "Tee", "Thé", "Chá", "茶", "お茶"],
        ["Рассвет"] = ["Dawn", "Amanecer", "Morgenrot", "Aube", "Amanhecer", "黎明", "夜明け"],
        ["Сон"] = ["Dream", "Sueño", "Traum", "Rêve", "Sonho", "梦境", "夢"],
        ["Взгляд"] = ["Gaze", "Mirada", "Blick", "Regard", "Olhar", "凝视", "まなざし"],
        ["Белый тигр в лунном свете"] = ["White tiger in the moonlight", "Tigre blanco a la luz de la luna", "Weißer Tiger im Mondlicht", "Tigre blanc au clair de lune", "Tigre branco ao luar", "月光下的白虎", "月明かりの白い虎"],
        ["Белый тигр смотрит в окно на горы"] = ["A white tiger looks out the window at the mountains", "Un tigre blanco mira las montañas por la ventana", "Ein weißer Tiger blickt aus dem Fenster auf die Berge", "Un tigre blanc regarde les montagnes par la fenêtre", "Um tigre branco olha pela janela para as montanhas", "白虎望向窗外的群山", "窓から山々を眺める白い虎"],
        ["Тигр смотрит вдаль со скалы"] = ["A tiger gazes into the distance from a cliff", "Un tigre mira a lo lejos desde un risco", "Ein Tiger blickt von einem Felsen in die Ferne", "Un tigre regarde au loin depuis un rocher", "Um tigre olha ao longe do alto de um penhasco", "老虎在山崖上眺望远方", "岩の上から遠くを見つめる虎"],
        ["Тигр потягивается"] = ["A tiger stretches", "Un tigre se estira", "Ein Tiger streckt sich", "Un tigre s’étire", "Um tigre se espreguiça", "老虎在伸懒腰", "伸びをする虎"],
        ["Тигр заслоняет глаза лапой"] = ["A tiger shades its eyes with a paw", "Un tigre se cubre los ojos con la pata", "Ein Tiger schirmt die Augen mit der Pfote ab", "Un tigre protège ses yeux avec sa patte", "Um tigre protege os olhos com a pata", "老虎用爪子遮住眼睛", "前足で目を覆う虎"],
        ["Тигр сидит прямо"] = ["A tiger sits upright", "Un tigre está sentado erguido", "Ein Tiger sitzt aufrecht", "Un tigre se tient bien droit", "Um tigre está sentado com as costas retas", "老虎端坐着", "背筋を伸ばして座る虎"],
        ["Тигр спит на лапах"] = ["A tiger sleeps with its head on its paws", "Un tigre duerme con la cabeza sobre las patas", "Ein Tiger schläft mit dem Kopf auf den Pfoten", "Un tigre dort la tête sur ses pattes", "Um tigre dorme com a cabeça nas patas", "老虎枕着前爪睡觉", "前足を枕にして眠る虎"],
        ["Тигр следит за бабочкой"] = ["A tiger watches a butterfly", "Un tigre sigue a una mariposa con la mirada", "Ein Tiger beobachtet einen Schmetterling", "Un tigre suit un papillon des yeux", "Um tigre observa uma borboleta", "老虎注视着蝴蝶", "蝶を目で追う虎"],
        ["Тигр смотрит на лист"] = ["A tiger looks at a leaf", "Un tigre mira una hoja", "Ein Tiger schaut auf ein Blatt", "Un tigre regarde une feuille", "Um tigre olha para uma folha", "老虎看着一片树叶", "葉を見つめる虎"],
        ["Тигр следит за светлячком"] = ["A tiger watches a firefly", "Un tigre sigue a una luciérnaga con la mirada", "Ein Tiger beobachtet ein Glühwürmchen", "Un tigre suit une luciole des yeux", "Um tigre observa um vaga-lume", "老虎注视着萤火虫", "蛍を目で追う虎"],
        ["Тигр прикрыл глаза"] = ["A tiger gently closes its eyes", "Un tigre cierra los ojos suavemente", "Ein Tiger schließt sanft die Augen", "Un tigre ferme doucement les yeux", "Um tigre fecha os olhos suavemente", "老虎轻轻闭上眼睛", "そっと目を閉じる虎"],
        ["В упражнении «Взгляд вдаль» вид из окна зависит только от местного времени суток."] = ["In “Look into the distance”, the window view depends only on the local time of day.", "En «Mira a lo lejos», la vista por la ventana depende solo de la hora local.", "Bei „In die Ferne schauen“ richtet sich der Ausblick nur nach der Ortszeit.", "Dans « Regardez au loin », la vue par la fenêtre dépend uniquement de l’heure locale.", "Em «Olhe ao longe», a vista da janela depende apenas da hora local.", "在“眺望远处”练习中，窗外景色仅取决于当地时间。", "「遠くを見る」では、窓の外の景色は現地の時刻だけで決まります。"],
        ["Короткие перерывы"] = ["Short breaks", "Pausas breves", "Kurze Pausen", "Pauses courtes", "Pausas curtas", "短休息", "小休憩"],
        ["Интервал, мин (1–{0})"] = ["Interval, min (1–{0})", "Intervalo, min (1–{0})", "Intervall, Min. (1–{0})", "Intervalle, min (1–{0})", "Intervalo, min (1–{0})", "间隔，分钟 (1–{0})", "間隔、分 (1–{0})"],
        ["Длительность, с (5–120)"] = ["Duration, sec (5–120)", "Duración, s (5–120)", "Dauer, Sek. (5–120)", "Durée, s (5–120)", "Duração, s (5–120)", "时长，秒 (5–120)", "長さ、秒 (5–120)"],
        ["Интервал коротких перерывов, минуты"] = ["Short break interval in minutes", "Intervalo entre pausas breves en minutos", "Abstand zwischen kurzen Pausen in Minuten", "Intervalle entre les pauses courtes en minutes", "Intervalo entre pausas curtas em minutos", "短休息间隔（分钟）", "小休憩の間隔（分）"],
        ["Длительность короткого перерыва, секунды"] = ["Short break duration in seconds", "Duración de la pausa breve en segundos", "Dauer der kurzen Pause in Sekunden", "Durée de la pause courte en secondes", "Duração da pausa curta em segundos", "短休息时长（秒）", "小休憩の長さ（秒）"],
        ["Показывать на весь экран"] = ["Show full screen", "Mostrar a pantalla completa", "Im Vollbild anzeigen", "Afficher en plein écran", "Mostrar em tela cheia", "全屏显示", "全画面で表示"],
        ["Предлагать посмотреть за окно"] = ["Suggest looking out the window", "Sugerir mirar por la ventana", "Blick aus dem Fenster vorschlagen", "Suggérer de regarder par la fenêtre", "Sugerir olhar pela janela", "提示看向窗外", "窓の外を見るように促す"],
        ["Выбор влияет только на предпросмотр"] = ["This choice only affects the preview", "Solo afecta a la vista previa", "Nur für die Vorschau", "Ce choix ne concerne que l’aperçu", "Esta escolha só afeta a prévia", "仅影响预览", "プレビューにのみ適用"],
        ["Упражнение для предпросмотра"] = ["Exercise to preview", "Ejercicio para la vista previa", "Übung für die Vorschau", "Exercice à prévisualiser", "Exercício para visualizar", "预览练习", "プレビューする運動"],
        ["Упражнение на перерыве"] = ["Short break exercise", "Ejercicio de la pausa", "Übung in der Kurzpause", "Exercice de la pause", "Exercício da pausa", "短休息练习", "小休憩の運動"],
        ["Для предпросмотра"] = ["Exercise to preview", "Vista previa", "Vorschau", "Aperçu", "Prévia", "预览练习", "プレビューする運動"],
        ["Чередовать"] = ["Rotate exercises", "Alternar ejercicios", "Übungen wechseln", "Alterner les exercices", "Alternar exercícios", "循环切换", "順番に切り替える"],
        ["Как на перерыве"] = ["Match short break", "Igual que en la pausa", "Wie in der Kurzpause", "Comme en pause", "Igual à pausa", "与短休息相同", "小休憩と同じ"],
        ["Для коротких перерывов по таймеру и из трея. Нажми «Сохранить» для применения."] = ["For scheduled short breaks and those started from the tray. Select Save to apply.", "Para las pausas cortas programadas y las iniciadas desde la bandeja. Pulsa Guardar para aplicar.", "Für geplante Kurzpausen und solche aus dem Infobereich. Zum Übernehmen auf Speichern klicken.", "Pour les pauses courtes programmées ou lancées depuis la zone de notification. Cliquez sur Enregistrer pour appliquer.", "Para pausas curtas agendadas ou iniciadas pela bandeja. Selecione Salvar para aplicar.", "适用于定时短休息和从托盘启动的短休息。选择“保存”以应用。", "定期的な小休憩とトレイから始める小休憩に使います。「保存」で適用します。"],
        ["Попробовать · 5 с"] = ["Preview · 5 sec", "Probar · 5 s", "Vorschau · 5 Sek.", "Aperçu · 5 s", "Testar · 5 s", "预览 · 5 秒", "プレビュー · 5 秒"],
        ["Предпросмотр короткого перерыва, 5 секунд"] = ["Preview a short break, 5 seconds", "Ver una pausa breve, 5 segundos", "Kurze Pause testen, 5 Sekunden", "Aperçu d’une pause courte, 5 secondes", "Prévia da pausa curta, 5 segundos", "预览短休息，5 秒", "小休憩を5秒間プレビュー"],
        ["Большие перерывы"] = ["Long breaks", "Pausas largas", "Lange Pausen", "Pauses longues", "Pausas longas", "长休息", "長い休憩"],
        ["Длительность, мин (1–30)"] = ["Duration, min (1–30)", "Duración, min (1–30)", "Dauer, Min. (1–30)", "Durée, min (1–30)", "Duração, min (1–30)", "时长，分钟 (1–30)", "長さ、分 (1–30)"],
        ["Интервал больших перерывов, минуты"] = ["Long break interval in minutes", "Intervalo entre pausas largas en minutos", "Abstand zwischen langen Pausen in Minuten", "Intervalle entre les pauses longues en minutes", "Intervalo entre pausas longas em minutos", "长休息间隔（分钟）", "長い休憩の間隔（分）"],
        ["Длительность большого перерыва, минуты"] = ["Long break duration in minutes", "Duración de la pausa larga en minutos", "Dauer der langen Pause in Minuten", "Durée de la pause longue en minutes", "Duração da pausa longa em minutos", "长休息时长（分钟）", "長い休憩の長さ（分）"],
        ["Предупреждение, с (0–{0})"] = ["Warning, sec (0–{0})", "Aviso, s (0–{0})", "Vorwarnung, Sek. (0–{0})", "Alerte, s (0–{0})", "Aviso, s (0–{0})", "提前提醒，秒 (0–{0})", "事前通知、秒 (0–{0})"],
        ["Строгий режим · выход по Esc"] = ["Strict mode · Esc to exit", "Modo estricto · Esc para salir", "Strenger Modus · Esc zum Beenden", "Mode strict · Échap pour quitter", "Modo estrito · Esc para sair", "严格模式 · 按 Esc 退出", "厳格モード · Esc で終了"],
        ["Попробовать большой · 5 с"] = ["Preview long break · 5 sec", "Probar pausa larga · 5 s", "Lange Pause testen · 5 Sek.", "Aperçu de la pause longue · 5 s", "Testar pausa longa · 5 s", "预览长休息 · 5 秒", "長い休憩をプレビュー · 5 秒"],
        ["Поведение"] = ["Behavior", "Comportamiento", "Verhalten", "Comportement", "Comportamento", "行为", "動作"],
        ["Считать бездействие отдыхом"] = ["Count idle time as a break", "Contar la inactividad como descanso", "Inaktivität als Pause zählen", "Compter l’inactivité comme une pause", "Contar inatividade como pausa", "将空闲时间计为休息", "操作しない時間を休憩とみなす"],
        ["Порог, мин (1–60)"] = ["Threshold, min (1–60)", "Umbral, min (1–60)", "Schwelle, Min. (1–60)", "Seuil, min (1–60)", "Limite, min (1–60)", "阈值，分钟 (1–60)", "しきい値、分 (1–60)"],
        ["Порог бездействия, минуты"] = ["Idle threshold in minutes", "Umbral de inactividad en minutos", "Inaktivitätsschwelle in Minuten", "Seuil d’inactivité en minutes", "Limite de inatividade em minutos", "空闲时间阈值（分钟）", "無操作時間のしきい値（分）"],
        ["Не мешать полноэкранным приложениям"] = ["Avoid interrupting full-screen apps", "No interrumpir apps a pantalla completa", "Vollbildanwendungen nicht stören", "Ne pas interrompre le plein écran", "Não interromper apps em tela cheia", "不打扰全屏应用", "全画面アプリの使用中は通知しない"],
        ["Анимация"] = ["Animation","Animación","Animation","Animation","Animação","动画","アニメーション"],
        ["Полная"] = ["Full","Completa","Vollständig","Complète","Completa","完整","すべて"],
        ["Только глаза"] = ["Eyes only","Solo ojos","Nur Augen","Yeux seulement","Só os olhos","仅眼睛","目のみ"],
        ["Отсутствует"] = ["Off","Desactivada","Aus","Désactivée","Desativada","关闭","なし"],
        ["Цвета"] = ["Colors","Colores","Farben","Couleurs","Cores","颜色","色"],
        ["Полноэкранный фон"] = ["Full-screen background","Fondo de pantalla completa","Vollbildhintergrund","Fond du plein écran","Fundo de tela inteira","全屏背景","全画面の背景"],
        ["Фон предупреждения"] = ["Warning background","Fondo del aviso","Warnhintergrund","Fond de l’alerte","Fundo do aviso","提醒背景","予告の背景"],
        ["Выбери цвет или введи #RRGGBB. По умолчанию оба фона чёрные."] = ["Pick a color or enter #RRGGBB. Both backgrounds default to black.","Elige un color o escribe #RRGGBB. Ambos fondos son negros por defecto.","Farbe wählen oder #RRGGBB eingeben. Beide Hintergründe sind standardmäßig schwarz.","Choisissez une couleur ou saisissez #RRGGBB. Les deux fonds sont noirs par défaut.","Escolha uma cor ou digite #RRGGBB. Ambos os fundos são pretos por padrão.","选择颜色或输入 #RRGGBB。两种背景默认为黑色。","色を選ぶか #RRGGBB を入力します。初期設定は両方とも黒です。"],
        ["Введи цвет в формате #RRGGBB."] = ["Enter a color as #RRGGBB.","Introduce un color en formato #RRGGBB.","Farbe als #RRGGBB eingeben.","Saisissez une couleur au format #RRGGBB.","Digite uma cor em #RRGGBB.","请输入 #RRGGBB 格式的颜色。","#RRGGBB 形式で入力してください。"],
        ["Без бликов"] = ["Reduce glare","Evita los reflejos","Blendung vermeiden","Évitez les reflets","Evite reflexos","减少反光","映り込み対策"],
        ["Если на экране блики, поверни монитор или прикрой шторы."] = ["If there’s glare, turn the screen or adjust the blinds.","Si hay reflejos, gira el monitor o ajusta las persianas.","Bei Spiegelungen den Bildschirm drehen oder die Jalousien anpassen.","En cas de reflets, tournez l’écran ou ajustez les stores.","Se houver reflexos, gire o monitor ou ajuste as cortinas.","如果有反光，请调整显示器角度或拉上窗帘。","画面に光が映る場合は、向きやカーテンを調整しましょう。"],
        ["Удобная поза"] = ["Sit comfortably","Postura cómoda","Bequem sitzen","Position confortable","Postura confortável","舒适坐姿","楽な姿勢"],
        ["Обопрись на спинку кресла, расслабь плечи и поставь стопы на опору."] = ["Rest your back, relax your shoulders and support your feet.","Apoya la espalda y los pies y relaja los hombros.","Lehn dich an, entspanne die Schultern und stelle die Füße auf.","Calez le dos, relâchez les épaules et posez les pieds à plat.","Apoie as costas e os pés e relaxe os ombros.","靠好椅背，放松肩膀，双脚放稳。","背もたれに寄りかかり、肩の力を抜いて足を床につけましょう。"],
        ["Звук после большого перерыва"] = ["Play a sound after long breaks", "Sonido al terminar la pausa larga", "Ton nach langen Pausen", "Son à la fin des pauses longues", "Som ao fim das pausas longas", "长休息结束时播放声音", "長い休憩の終了時に音を鳴らす"],
        ["Запускать вместе с Windows"] = ["Start with Windows", "Iniciar con Windows", "Mit Windows starten", "Lancer au démarrage de Windows", "Iniciar com o Windows", "随 Windows 启动", "Windows と同時に起動"],
        ["Автозапуск недоступен"] = ["Startup option unavailable", "Inicio automático no disponible", "Autostart nicht verfügbar", "Démarrage automatique indisponible", "Inicialização automática indisponível", "无法设置开机启动", "自動起動を設定できません"],
        ["_Сохранить"] = ["_Save", "_Guardar", "_Speichern", "_Enregistrer", "_Salvar", "保存(_S)", "保存(_S)"],
        ["В _трей"] = ["To _tray", "A la _bandeja", "In den _Infobereich", "_Réduire", "_Minimizar", "最小化到托盘(_T)", "トレイに格納(_T)"],
        ["Esc · Закрыть без сохранения"] = ["Esc · Close without saving", "Esc · Cerrar sin guardar", "Esc · Ohne Speichern schließen", "Échap · Fermer sans enregistrer", "Esc · Fechar sem salvar", "Esc · 关闭且不保存", "Esc · 保存せずに閉じる"],
        ["Интервал большого перерыва"] = ["Long break interval", "Intervalo entre pausas largas", "Intervall für lange Pausen", "Intervalle des pauses longues", "Intervalo entre pausas longas", "长休息间隔", "長い休憩の間隔"],
        ["Интервал короткого перерыва"] = ["Short break interval", "Intervalo entre pausas breves", "Intervall für kurze Pausen", "Intervalle des pauses courtes", "Intervalo entre pausas curtas", "短休息间隔", "小休憩の間隔"],
        ["Длительность короткого перерыва"] = ["Short break duration", "Duración de la pausa breve", "Dauer der kurzen Pause", "Durée de la pause courte", "Duração da pausa curta", "短休息时长", "小休憩の長さ"],
        ["Длительность большого перерыва"] = ["Long break duration", "Duración de la pausa larga", "Dauer der langen Pause", "Durée de la pause longue", "Duração da pausa longa", "长休息时长", "長い休憩の長さ"],
        ["Предупреждение"] = ["Warning", "Aviso", "Vorwarnung", "Alerte", "Aviso", "提前提醒", "事前通知"],
        ["Порог бездействия"] = ["Idle threshold", "Umbral de inactividad", "Inaktivitätsschwelle", "Seuil d’inactivité", "Limite de inatividade", "空闲时间阈值", "無操作時間のしきい値"],
        ["{0}. Введи число от {1} до {2}."] = ["{0}. Enter a number from {1} to {2}.", "{0}. Introduce un número del {1} al {2}.", "{0}. Gib eine Zahl von {1} bis {2} ein.", "{0}. Saisissez un nombre de {1} à {2}.", "{0}. Digite um número de {1} a {2}.", "{0}。请输入 {1} 到 {2} 之间的数字。", "{0}には {1} から {2} の数値を入力してください。"],
        ["Настройки сохранены."] = ["Settings saved.", "Cambios guardados.", "Einstellungen gespeichert.", "Paramètres enregistrés.", "Configurações salvas.", "设置已保存。", "設定を保存しました。"],
        ["Прежние настройки не прочитаны. Нажми «Сохранить», чтобы создать новый файл."] = ["Could not import old settings. Select Save to create a new file.", "No se pudo importar la configuración anterior. Pulsa Guardar para crear un archivo nuevo.", "Import fehlgeschlagen. Wähle Speichern, um eine neue Datei anzulegen.", "Import impossible. Sélectionnez Enregistrer pour créer un nouveau fichier.", "Falha ao importar as configurações anteriores. Selecione Salvar para criar um arquivo.", "无法导入旧设置。选择“保存”以创建新文件。", "以前の設定を読み込めませんでした。「保存」で新しいファイルを作成できます。"],
        ["Не удалось прочитать preferences.json. Проверь файл и перезапусти TigerEye."] = ["Could not read preferences.json. Check the file and restart TigerEye.", "No se pudo leer preferences.json. Revisa el archivo y reinicia TigerEye.", "preferences.json ist nicht lesbar. Prüfe die Datei und starte TigerEye neu.", "Impossible de lire preferences.json. Vérifiez le fichier et redémarrez TigerEye.", "Não foi possível ler preferences.json. Verifique o arquivo e reinicie o TigerEye.", "无法读取 preferences.json。请检查文件并重启 TigerEye。", "preferences.json を読み取れません。ファイルを確認して TigerEye を再起動してください。"],
        ["Для этого файла настроек нужна более новая версия TigerEye."] = ["This settings file requires a newer version of TigerEye.", "Este archivo de configuración requiere una versión más reciente de TigerEye.", "Diese Einstellungsdatei erfordert eine neuere Version von TigerEye.", "Ce fichier de paramètres nécessite une version plus récente de TigerEye.", "Este arquivo de configurações requer uma versão mais recente do TigerEye.", "此设置文件需要更新版本的 TigerEye。", "この設定ファイルには新しいバージョンの TigerEye が必要です。"],
        ["Файл настроек изменился. Перезапусти TigerEye."] = ["The settings file has changed. Restart TigerEye.", "El archivo de configuración ha cambiado. Reinicia TigerEye.", "Die Einstellungsdatei wurde geändert. Starte TigerEye neu.", "Le fichier de paramètres a changé. Redémarrez TigerEye.", "O arquivo de configurações mudou. Reinicie o TigerEye.", "设置文件已更改。请重启 TigerEye。", "設定ファイルが変更されました。TigerEye を再起動してください。"],
        ["Не удалось записать preferences.json. Проверь права на запись в папке TigerEye.exe."] = ["Could not write preferences.json. Check write access to the folder containing TigerEye.exe.", "No se pudo guardar preferences.json. Comprueba los permisos de escritura en la carpeta de TigerEye.exe.", "preferences.json konnte nicht gespeichert werden. Prüfe die Schreibrechte im Ordner von TigerEye.exe.", "Écriture de preferences.json impossible. Vérifiez les droits d’écriture dans le dossier de TigerEye.exe.", "Não foi possível gravar preferences.json. Verifique a permissão de gravação na pasta de TigerEye.exe.", "无法写入 preferences.json。请检查 TigerEye.exe 所在文件夹的写入权限。", "preferences.json に書き込めません。TigerEye.exe のあるフォルダーの書き込み権限を確認してください。"],
        ["Не удалось сохранить. {0}"] = ["Could not save. {0}", "No se pudo guardar. {0}", "Speichern fehlgeschlagen. {0}", "Échec de l’enregistrement. {0}", "Não foi possível salvar. {0}", "无法保存。{0}", "保存できませんでした。{0}"],
        ["Экран недоступен. Показ отменён."] = ["Display unavailable. Reminder cancelled.", "Pantalla no disponible. Aviso cancelado.", "Bildschirm nicht verfügbar. Hinweis abgebrochen.", "Écran indisponible. Rappel annulé.", "Tela indisponível. Lembrete cancelado.", "显示器不可用。已取消提醒。", "画面が利用できないため通知を取り消しました。"],
        ["Пауза: {0}"] = ["Paused: {0}", "En pausa: {0}", "Pausiert: {0}", "En pause : {0}", "Em pausa: {0}", "已暂停：{0}", "一時停止中：{0}"],
        ["Отсутствие засчитывается как отдых"] = ["Idle time counts as a break", "La inactividad cuenta como descanso", "Inaktivität zählt als Pause", "L’inactivité compte comme une pause", "A inatividade conta como pausa", "空闲时间计为休息", "無操作時間を休憩として計算中"],
        ["Короткий отдых засчитан"] = ["Short break counted", "Pausa breve registrada", "Kurze Pause angerechnet", "Pause courte comptabilisée", "Pausa curta registrada", "已计入短休息", "小休憩として記録しました"],
        ["Вне рабочего времени"] = ["Outside work hours", "Fuera del horario laboral", "Außerhalb der Arbeitszeit", "Hors des heures de travail", "Fora do expediente", "非工作时间", "勤務時間外"],
        ["Начало работы — {0}"] = ["Work starts at {0}", "Inicio de jornada — {0}", "Arbeitsbeginn — {0}", "Début de journée — {0}", "Início do expediente — {0}", "开始工作 — {0}", "勤務開始 — {0}"],
        ["Короткий перерыв: {0}"] = ["Short break: {0}", "Pausa breve: {0}", "Kurze Pause: {0}", "Pause courte : {0}", "Pausa curta: {0}", "短休息：{0}", "小休憩：{0}"],
        ["Большой перерыв: {0}"] = ["Long break: {0}", "Pausa larga: {0}", "Lange Pause: {0}", "Pause longue : {0}", "Pausa longa: {0}", "长休息：{0}", "長い休憩：{0}"],
        ["Большой перерыв через {0}"] = ["Long break in {0}", "Pausa larga en {0}", "Lange Pause in {0}", "Pause longue dans {0}", "Pausa longa em {0}", "距长休息还有 {0}", "長い休憩まで {0}"],
        ["Напоминания выключены"] = ["Reminders off", "Avisos desactivados", "Erinnerungen aus", "Rappels désactivés", "Lembretes desativados", "提醒已关闭", "通知はオフです"],
        ["Полный экран · {0}"] = ["Full screen · {0}", "Pantalla completa · {0}", "Vollbild · {0}", "Plein écran · {0}", "Tela cheia · {0}", "全屏 · {0}", "全画面 · {0}"],
        ["Полный экран · отсчёт приостановлен"] = ["Full screen · timer paused", "Pantalla completa · pausa del temporizador", "Vollbild · Timer pausiert", "Plein écran · décompte suspendu", "Tela cheia · contagem pausada", "全屏 · 计时已暂停", "全画面 · タイマー停止中"],
        ["Предпросмотр {0}  ·  {1}"] = ["Preview {0}  ·  {1}", "Vista previa {0}  ·  {1}", "Vorschau {0}  ·  {1}", "Aperçu {0}  ·  {1}", "Prévia {0}  ·  {1}", "预览 {0}  ·  {1}", "プレビュー {0}  ·  {1}"],
        ["Короткий: {0}"] = ["Short: {0}", "Breve: {0}", "Kurz: {0}", "Courte : {0}", "Curta: {0}", "短休息：{0}", "小休憩：{0}"],
        ["Большой: {0}"] = ["Long: {0}", "Larga: {0}", "Lang: {0}", "Longue : {0}", "Longa: {0}", "长休息：{0}", "長い休憩：{0}"],
        ["Открыть TigerEye"] = ["Open TigerEye", "Abrir TigerEye", "TigerEye öffnen", "Ouvrir TigerEye", "Abrir TigerEye", "打开 TigerEye", "TigerEye を開く"],
        ["Короткий перерыв сейчас"] = ["Take a short break now", "Iniciar pausa breve", "Kurze Pause starten", "Prendre une pause courte", "Iniciar pausa curta", "立即开始短休息", "今すぐ小休憩を開始"],
        ["Большой перерыв сейчас"] = ["Take a long break now", "Iniciar pausa larga", "Lange Pause starten", "Prendre une pause longue", "Iniciar pausa longa", "立即开始长休息", "今すぐ長い休憩を開始"],
        ["Выйди из полноэкранного режима перед перерывом."] = ["Exit full screen before starting a break.", "Sal de la pantalla completa antes de la pausa.", "Verlasse vor der Pause den Vollbildmodus.", "Quittez le plein écran avant la pause.", "Saia da tela cheia antes da pausa.", "请先退出全屏模式再开始休息。", "休憩を開始する前に全画面表示を終了してください。"],
        ["Приостановить"] = ["Pause reminders", "Pausar avisos", "Erinnerungen pausieren", "Suspendre les rappels", "Pausar lembretes", "暂停提醒", "通知を一時停止"],
        ["На 15 минут"] = ["15 minutes", "15 minutos", "15 Minuten", "15 minutes", "15 minutos", "15 分钟", "15 分間"],
        ["На 1 час"] = ["1 hour", "1 hora", "1 Stunde", "1 heure", "1 hora", "1 小时", "1 時間"],
        ["На 3 часа"] = ["3 hours", "3 horas", "3 Stunden", "3 heures", "3 horas", "3 小时", "3 時間"],
        ["Возобновить"] = ["Resume", "Reanudar", "Fortsetzen", "Reprendre", "Retomar", "恢复", "再開"],
        ["Выйти"] = ["Quit", "Salir", "Beenden", "Quitter", "Sair", "退出", "終了"],
        ["Дождись завершения перерыва."] = ["Wait for the break to end.", "Espera a que termine la pausa.", "Warte bis zum Ende der Pause.", "Attendez la fin de la pause.", "Aguarde o fim da pausa.", "请等待休息结束。", "休憩が終わるまでお待ちください。"],
        ["Параметры перерывов сохранены, но изменить автозапуск не удалось."] = ["Break settings saved. Could not change automatic startup.", "Pausas guardadas. No se pudo cambiar el inicio automático.", "Pausen gespeichert. Autostart konnte nicht geändert werden.", "Pauses enregistrées. Impossible de modifier le démarrage automatique.", "Pausas salvas. Não foi possível alterar a inicialização automática.", "休息设置已保存，但未能更改开机启动选项。", "休憩設定を保存しましたが、自動起動を変更できませんでした。"],
        ["Предпросмотр будет доступен после перерыва."] = ["Preview will be available after the break.", "Podrás ver la vista previa tras la pausa.", "Die Vorschau ist nach der Pause verfügbar.", "L’aperçu sera disponible après la pause.", "A prévia estará disponível após a pausa.", "休息结束后可预览。", "休憩後にプレビューできます。"],
        ["Предпросмотр недоступен в полноэкранном режиме."] = ["Preview unavailable in full-screen mode.", "La vista previa no está disponible en pantalla completa.", "Im Vollbildmodus ist keine Vorschau verfügbar.", "Aperçu indisponible en plein écran.", "A prévia não está disponível em tela cheia.", "全屏模式下无法预览。", "全画面表示中はプレビューできません。"],
        ["Не удалось определить путь к TigerEye."] = ["Could not locate TigerEye.", "No se encontró la ruta de TigerEye.", "Der Pfad zu TigerEye wurde nicht gefunden.", "Chemin de TigerEye introuvable.", "Não foi possível localizar o TigerEye.", "找不到 TigerEye 路径。", "TigerEye の場所が見つかりませんでした。"],
        ["Для автозапуска запусти TigerEye.exe напрямую."] = ["Open TigerEye.exe directly to enable automatic startup.", "Ejecuta TigerEye.exe directamente para activar el inicio automático.", "Starte TigerEye.exe direkt, um den Autostart zu aktivieren.", "Ouvrez directement TigerEye.exe pour activer le démarrage automatique.", "Abra TigerEye.exe diretamente para ativar a inicialização automática.", "请直接运行 TigerEye.exe 以启用开机启动。", "自動起動を有効にするには TigerEye.exe を直接開いてください。"],
        ["Раздел автозапуска недоступен."] = ["Startup settings are unavailable.", "La configuración de inicio no está disponible.", "Die Autostart-Einstellungen sind nicht verfügbar.", "Les paramètres de démarrage sont indisponibles.", "As configurações de inicialização não estão disponíveis.", "无法访问启动设置。", "起動設定にアクセスできません。"],
        ["TigerEye: предупреждение"] = ["TigerEye: warning", "TigerEye: aviso", "TigerEye: Vorwarnung", "TigerEye : alerte", "TigerEye: aviso", "TigerEye：提醒", "TigerEye：事前通知"],
        ["TigerEye: короткий перерыв"] = ["TigerEye: short break", "TigerEye: pausa breve", "TigerEye: kurze Pause", "TigerEye : pause courte", "TigerEye: pausa curta", "TigerEye：短休息", "TigerEye：小休憩"],
        ["TigerEye: большой перерыв"] = ["TigerEye: long break", "TigerEye: pausa larga", "TigerEye: lange Pause", "TigerEye : pause longue", "TigerEye: pausa longa", "TigerEye：长休息", "TigerEye：長い休憩"],
        ["ПРЕДПРОСМОТР"] = ["PREVIEW", "VISTA PREVIA", "VORSCHAU", "APERÇU", "PRÉVIA", "预览", "プレビュー"],
        ["КОРОТКИЙ ПЕРЕРЫВ"] = ["SHORT BREAK", "PAUSA BREVE", "KURZE PAUSE", "PAUSE COURTE", "PAUSA CURTA", "短休息", "小休憩"],
        ["До начала"] = ["Starts in", "Comienza en", "Beginn in", "Début dans", "Começa em", "距开始", "開始まで"],
        ["БОЛЬШОЙ ПЕРЕРЫВ"] = ["LONG BREAK", "PAUSA LARGA", "LANGE PAUSE", "PAUSE LONGUE", "PAUSA LONGA", "长休息", "長い休憩"],
        ["Перерыв на {0} мин"] = ["{0} min break", "Pausa de {0} min", "{0} Min. Pause", "Pause de {0} min", "Pausa de {0} min", "休息 {0} 分钟", "{0} 分間の休憩"],
        ["Экран подождёт"] = ["The screen can wait", "La pantalla puede esperar", "Der Bildschirm kann warten", "L’écran peut attendre", "A tela pode esperar", "暂时离开屏幕吧", "画面から離れましょう"],
        ["Сохрани работу перед перерывом."] = ["Save your work before the break.", "Guarda tu trabajo antes de la pausa.", "Speichere vor der Pause deine Arbeit.", "Enregistrez votre travail avant la pause.", "Salve seu trabalho antes da pausa.", "休息前请保存工作。", "休憩前に作業を保存してください。"],
        ["Встань, разомнись или просто отойди от экрана."] = ["Stand up, stretch or step away from the screen.", "Levántate, estírate o aléjate de la pantalla.", "Steh auf, streck dich oder geh kurz vom Bildschirm weg.", "Levez-vous, étirez-vous ou éloignez-vous de l’écran.", "Levante-se, alongue-se ou afaste-se da tela.", "站起来伸个懒腰，或离开屏幕一会儿。", "立ち上がって伸びをしたり、画面から離れたりしましょう。"],
        ["Оставшееся время"] = ["Time left", "Tiempo restante", "Verbleibende Zeit", "Temps restant", "Tempo restante", "剩余时间", "残り時間"],
        ["Оставшееся время {0}"] = ["Time left {0}", "Tiempo restante {0}", "Verbleibende Zeit {0}", "Temps restant {0}", "Tempo restante {0}", "剩余时间 {0}", "残り時間 {0}"],
        ["Закрыть предпросмотр"] = ["Close preview", "Cerrar vista previa", "Vorschau schließen", "Fermer l’aperçu", "Fechar prévia", "关闭预览", "プレビューを閉じる"],
        ["Начать сейчас"] = ["Start now", "Empezar ahora", "Jetzt starten", "Commencer", "Iniciar agora", "立即开始", "今すぐ開始"],
        ["Отложить на {0} мин"] = ["Postpone {0} min", "Aplazar {0} min", "Um {0} Min. verschieben", "Reporter de {0} min", "Adiar {0} min", "推迟 {0} 分钟", "{0} 分延期"],
        ["Пропустить цикл"] = ["Skip this cycle", "Omitir ciclo", "Zyklus überspringen", "Passer ce cycle", "Pular ciclo", "跳过本轮", "今回はスキップ"],
        ["Строгий режим. Отложить нельзя."] = ["Strict mode. No postponement.", "Modo estricto. No se puede aplazar.", "Strenger Modus. Kein Aufschub.", "Mode strict. Report désactivé.", "Modo estrito. Não é possível adiar.", "严格模式下无法推迟。", "厳格モードでは延期できません。"],
        ["Аварийный выход"] = ["Emergency exit", "Salida de emergencia", "Notausstieg", "Sortie d’urgence", "Saída de emergência", "紧急退出", "緊急終了"],
        ["Завершить перерыв"] = ["End break", "Terminar pausa", "Pause beenden", "Terminer la pause", "Encerrar pausa", "结束休息", "休憩を終了"],
        ["Аварийный выход (Esc)"] = ["Emergency exit (Esc)", "Salida de emergencia (Esc)", "Notausstieg (Esc)", "Sortie d’urgence (Échap)", "Saída de emergência (Esc)", "紧急退出 (Esc)", "緊急終了 (Esc)"],
        ["Завершить перерыв (Esc)"] = ["End break (Esc)", "Terminar pausa (Esc)", "Pause beenden (Esc)", "Terminer la pause (Échap)", "Encerrar pausa (Esc)", "结束休息 (Esc)", "休憩を終了 (Esc)"],
        ["Взгляд в стороны"] = ["Side to side", "De lado a lado", "Links und rechts", "De gauche à droite", "De um lado ao outro", "左右看", "左右を見る"],
        ["Посмотри влево, затем вправо. Верни взгляд в центр."] = ["Look left, then right. Return to the center.", "Mira a la izquierda, luego a la derecha y vuelve al centro.", "Schau nach links, dann nach rechts und zurück zur Mitte.", "Regardez à gauche, puis à droite et revenez au centre.", "Olhe para a esquerda, depois para a direita e volte ao centro.", "向左看，再向右看，然后看向正前方。", "左、右の順に見て、正面に視線を戻しましょう。"],
        ["Вверх и вниз"] = ["Up and down", "Arriba y abajo", "Oben und unten", "De haut en bas", "Para cima e para baixo", "上下看", "上下を見る"],
        ["Посмотри вверх, затем вниз. Двигай глазами плавно."] = ["Slowly look up, then down.", "Mira hacia arriba y luego hacia abajo, sin prisa.", "Blicke langsam nach oben und dann nach unten.", "Regardez lentement vers le haut, puis vers le bas.", "Olhe devagar para cima e depois para baixo.", "缓慢地向上看，再向下看。", "ゆっくりと上を見てから下を見ましょう。"],
        ["По кругу"] = ["In a circle", "En círculo", "Im Kreis", "En cercle", "Em círculo", "转动眼睛", "円を描く"],
        ["Нарисуй взглядом небольшой круг в удобном темпе."] = ["Trace a small circle with your eyes at your own pace.", "Traza un círculo pequeño con la mirada a tu ritmo.", "Zeichne mit den Augen in Ruhe einen kleinen Kreis.", "Tracez un petit cercle du regard à votre rythme.", "Desenhe um pequeno círculo com os olhos no seu ritmo.", "按舒适的速度，用视线画一个小圈。", "無理のない速さで、視線で小さな円を描きましょう。"],
        ["Глаза отдыхают"] = ["Rest your eyes", "Descansa la vista", "Augen entspannen", "Reposez vos yeux", "Descanse os olhos", "闭目休息", "目を休める"],
        ["Мягко закрой глаза на пару секунд и снова открой."] = ["Gently close your eyes for a moment, then open them.", "Cierra los ojos suavemente unos segundos y vuelve a abrirlos.", "Schließe kurz sanft die Augen und öffne sie wieder.", "Fermez doucement les yeux un instant, puis rouvrez-les.", "Feche os olhos suavemente por um instante e abra-os de novo.", "轻轻闭上眼睛，稍等片刻再睁开。", "そっと目を閉じ、数秒後に開きましょう。"],
        ["Взгляд вдаль"] = ["Look into the distance", "Mira a lo lejos", "In die Ferne schauen", "Regardez au loin", "Olhe ao longe", "眺望远处", "遠くを見る"],
        ["Посмотри за окно на дерево или здание в 6 м или дальше."] = ["Look out the window at a tree or building at least 6 m away.","Mira por la ventana un árbol o edificio a 6 m o más.","Schau aus dem Fenster auf einen Baum oder ein Gebäude in mindestens 6 m Entfernung.","Regardez par la fenêtre un arbre ou un bâtiment à 6 m ou plus.","Olhe pela janela para uma árvore ou prédio a pelo menos 6 m.","看看窗外至少 6 米远的树或建筑。","窓の外の6メートル以上離れた木や建物を見ましょう。"],
        ["Отведи взгляд от экрана. Посмотри вдаль, по возможности на 6 м или дальше."] = ["Look away from the screen, at least 6 m away if possible.","Aparta la vista de la pantalla y mira a 6 m o más si puedes.","Schau vom Bildschirm weg, möglichst 6 m weit oder weiter.","Détournez les yeux de l’écran et regardez si possible à 6 m ou plus.","Desvie o olhar da tela e olhe a pelo menos 6 m, se possível.","移开视线，尽量看向 6 米以外。","画面から目を離し、できれば6メートル以上先を見ましょう。"],
        ["Время размяться"] = ["Time to stretch", "Hora de estirarse", "Zeit zum Strecken", "Étirez-vous", "Hora de se alongar", "伸展一下", "体を伸ばす"],
        ["Опусти плечи и немного потянись. Экран подождёт."] = ["Relax your shoulders and stretch a little.", "Relaja los hombros y estírate un poco.", "Lass die Schultern sinken und streck dich ein wenig.", "Relâchez les épaules et étirez-vous un peu.", "Relaxe os ombros e alongue-se um pouco.", "放松肩膀，轻轻伸展一下身体。", "肩の力を抜いて、軽く伸びをしましょう。"],
        ["Мягкое моргание"] = ["Gentle blinking", "Parpadeo suave", "Sanft blinzeln", "Clignez des yeux", "Piscar suavemente", "轻轻眨眼", "軽くまばたき"],
        ["Отведи взгляд от экрана и спокойно поморгай."] = ["Look away from the screen and blink gently.", "Aparta la vista de la pantalla y parpadea suavemente.", "Schau vom Bildschirm weg und blinzle sanft.", "Détournez les yeux de l’écran et clignez doucement des yeux.", "Desvie o olhar da tela e pisque suavemente.", "把视线移开屏幕，轻轻眨眨眼。", "画面から目を離し、軽くまばたきしましょう。"],
    };
}
