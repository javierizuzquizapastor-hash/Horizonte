// Inglés. Los textos se escriben en español en el código; scripts/Compilar.ps1 mete el inglés de src/ingles.txt.
// Aquí: qué idioma toca y cómo se entiende lo que se pide en inglés (se pasa a la orden española equivalente).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class Idioma {
  // Se decide una vez, antes de crear nada: cambiarlo reinicia Horizonte.
  public static readonly bool Ingles = Elegido() == "en";
  public static readonly string Codigo = Ingles ? @"en" : @"es";

  static string Elegido() {
    try {
      var f = Entorno.Ruta(@"preferencias.json");
      var m = File.Exists(f) ? Regex.Match(File.ReadAllText(f), @"""Idioma""\s*:\s*""(\w+)""") : Match.Empty;
      if (m.Success) return m.Groups[1].Value;
    } catch (IOException) { } catch (UnauthorizedAccessException) { }
    return DeWindows();
  }
  // Sin elegir: el de Windows. Las pruebas se escriben en español.
  public static string DeWindows() {
    return Environment.GetEnvironmentVariable(@"HORIZONTE_PRUEBAS") == @"1" || Regex.IsMatch(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, @"^(es|ca|gl|eu)$") ? @"es" : @"en";
  }

  const string PC = @"(?: (?:my|the|this))?(?: (?:pc|computer|laptop|machine|system))?", On = @"(?:turn on|enable|activate|show|start|use|switch on|put on|switch to|i want|set)", Off = @"(?:turn off|disable|deactivate|hide|stop|remove|switch off|get rid of)";
  static readonly string[] Numeros = { @"zero", @"one", @"two", @"three", @"four", @"five", @"six", @"seven", @"eight", @"nine", @"ten", @"eleven", @"twelve", @"thirteen", @"fourteen", @"fifteen", @"sixteen", @"seventeen", @"eighteen", @"nineteen", @"twenty" };
  static readonly string[] Decenas = { @"thirty", @"forty", @"fifty", @"sixty", @"seventy", @"eighty", @"ninety" };

  // Lo dicho en inglés (en minúsculas y sin signos) y la orden española que hace lo mismo. Gana la primera.
  static readonly string[] Reglas = {
    // sonido, brillo y música
    @"(?:turn |bring )?(?:the )?(volume|sound|brightness) (?:up |down )?(?:to|at) (\d{1,3})(?: ?%| percent)?|(?:set|put|turn(?: up| down)?|change|raise|lower|increase|decrease)(?: the)? (volume|sound|brightness) (?:to|at) (\d{1,3})(?: ?%| percent)?", @"#1#3 al $2$4",
    @"(?:set |put |turn )?(?:the )?(volume|sound|brightness) (?:to |at )?(?:max|maximum|full)|(?:full|max|maximum) (volume|brightness)", @"#1#2 al maximo",
    @"(?:turn up|raise|increase|louder)(?: the)? ?(volume|sound|brightness)?|turn(?: the)? (volume|sound|brightness) up|louder", @"sube #1#2",
    @"(?:turn down|lower|decrease|reduce)(?: the)? ?(volume|sound|brightness)?|turn(?: the)? (volume|sound|brightness) down|quieter", @"baja #1#2",
    @"mute(?: the| my)?(?: sound| volume| pc| computer)?|(?:turn off|silence)(?: the)? (?:sound|volume)", @"silencia",
    @"unmute(?: the)?(?: sound| volume)?|turn(?: the)? (?:sound|volume)(?: back)? on|turn on(?: the)? sound", @"activa el sonido",
    @"(?:next|skip)(?: the| this)?(?: song| track)?|play(?: the)? next(?: song| track)?", @"siguiente",
    @"(?:previous|last)(?: song| track)|previous|play(?: the)? previous(?: song| track)?", @"anterior",
    @"(?:pause|stop|resume|play)(?: the| my| some)?(?: music| song| video)|pause", @"pausa",
    // notas
    @"(?:note(?: down)?|write down|jot down|take a note)(?: that|:)? (.+)", @"apunta $1",
    @"(?:read|show)(?: me)?(?: my| the)? notes?|what(?: did i write| does (?:my|the) note say).*", @"lee la nota",
    // alarmas
    @"(?:set|start|create|make|put)?(?: me)?(?: an?| the)? ?(\d+(?:[.,]\d+)?)[ -]?(second|minute|min|hour)s?[ -](?:timer|alarm|countdown)", @"temporizador $1 #2",
    @"(?:(?:set|start|create|make|put)(?: me)?(?: an?| the)? )?(?:timer|alarm|countdown)(?: for| of| in)? (\d+(?:[.,]\d+)?) ?(second|minute|min|hour)s?", @"temporizador $1 #2",
    @"(?:remind|tell|warn|alert|wake|notify) me(?: up)?(?: again)? in (\d+(?:[.,]\d+)?) ?(second|minute|min|hour)s?(?: .*)?", @"avisame en $1 #2",
    @"(?:(?:set|create|make|put)(?: me)?(?: an?| the)? )?(?:timer|alarm)(?: for| at)? (\d{1,2})(?:[:.](\d{2}))?(?: ?(am|pm))?(?: o'?clock)?", @"alarma a las @1:2:3",
    @"(?:remind|tell|warn|alert|wake|notify) me(?: up)? at (\d{1,2})(?:[:.](\d{2}))?(?: ?(am|pm))?(?: o'?clock)?(?: .*)?", @"avisame a las @1:2:3",
    @"(?:(?:set|start|create|make|put)(?: me)?(?: an?| the)? )?(timer|alarm|countdown)", @"pon un temporizador",
    @"(?:what|which|show|see|my)(?: me)?(?: my| the)? ?(?:alarms|timers).*", @"ver alarmas",
    // medidas y cuentas
    @"(?:convert |change |how much is |what is |what's )?(-?\d[\d.,]*) ?([a-z][a-z/ 2]*?|°c|°f) (?:to|in|into) ([a-z][a-z/ 2]*)", @"$1 $2 a $3",
    @"how many ([a-z]+) (?:are|is|in|are in|are there in) (-?\d[\d.,]*|an?) ([a-z/]+)", @"$2 $3 a $1",
    @"(?:what is|what's|calculate|how much is|compute)? ?(\d[\d.,]*) ?(?:%|percent) of (\d[\d.,]*)", @"$1 % de $2",
    @"(?:what is|what's|calculate|how much is|compute)? ?([\d.,()]+(?: ?(?:\+|-|\*|/|x|times|plus|minus|divided by|over) ?[\d.,()]+)+)", @"=$1",
    // jugar
    @"(?:set up|configure|tune|optimi[sz]e|adjust|prepare)(?: me)?(?: the| my)? (?:game mode|gaming mode|msi afterburner|afterburner|rivatuner|rtss|gaming programs|games).*", @"ajusta el modo juego",
    @"(?:how is|what's|show|see)(?: me)?(?: the| my)? (?:game mode|afterburner|rivatuner)(?: settings?)?(?: set up| configured)?", @"como esta el modo juego",
    @"install(?: me)?(?: the)? (?:msi afterburner|afterburner|rivatuner|gaming programs)", @"instala afterburner",
    @"(?:remove|turn off|disable)(?: the)? (?:fps|frame rate|frames?) (?:limit|cap)|(?:unlock|uncap)(?: the)? (?:fps|frame rate)", @"quita el limite de fps",
    @"(?:limit|cap|set|lock)(?: the| my)?(?: fps| frame rate| games| frames?)?(?: limit| cap)?(?: to| at)? (\d{2,3})(?: fps| frames?(?: per second)?)?", @"limita los fps a $1",
    On + @"(?: me)?(?: the)? (?:fps|frame rate)(?: counter)?(?: while (?:playing|gaming)| in games)?", @"pon los fps",
    Off + @"(?: the)? (?:fps|frame rate)(?: counter)?(?: while (?:playing|gaming)| in games)?", @"quita los fps",
    @"(?:use|set|load)(?: the)?(?: afterburner)? profile ([1-5])(?: (?:from|of|in)(?: msi)? afterburner)? (?:after|when i (?:stop|finish))(?: playing| gaming)?", @"usa el perfil $1 al terminar",
    @"(?:use|set|load)(?: the)?(?: afterburner)? profile ([1-5])(?: (?:from|of|in)(?: msi)? afterburner)?(?: (?:while|when)(?: i(?:'m)?)? (?:play|playing|gaming|game))?", @"usa el perfil $1",
    @"(?:don't|do not|never) close (.+?) (?:when|while)(?: i(?:'m)?)? (?:play|playing|gaming|game)|(?:keep|leave) (.+?) open (?:when|while)(?: i(?:'m)?)? (?:play|playing|gaming|game)", @"no cierres $1$2 al jugar",
    @"close (.+?) (?:when|while)(?: i(?:'m)?)? (?:play|playing|gaming|game)", @"cierra $1 al jugar",
    @"(?:play(?:ing)?|game) (?:quietly|silently|in silence)|(?:quiet|silent) (?:mode|gaming)", @"jugar en silencio",
    @"(?:" + Off + @"|end|exit|leave|quit)(?: the)? (?:game|gaming)(?: mode)?|i(?:'m| am| have|'ve)?(?: done| finished) (?:playing|gaming)", @"quita el modo juego",
    @"(?:" + On + @"(?: the)? )?(?:game|gaming) mode(?: on)?|(?:i(?:'m| am) going to|i want to|let's) (?:play|game)(?!.*\bin\b).*|optimi[sz]e(?:" + PC + @")? for gaming", @"modo juego",
    @"(?:find|search for|look for|add)(?: all)?(?: my)?(?: steam| epic)? games", @"busca mis juegos",
    @"how (?:much|long|many hours) have i (?:played|been playing).*", @"cuanto he jugado",
    @"(?:can|could|will)(?: (?:my|this|the) (?:pc|computer|laptop))? (?:run|play|handle) (.+?)(?: on (?:my|this) (?:pc|computer|laptop))?|can i (?:run|play) (.+?)(?: on (?:my|this) (?:pc|computer|laptop))?", @"puedo jugar a $1$2",
    // el equipo
    @"(?:optimi[sz]e|improve|boost|speed up|fix)(?: the| my)? (?:wi-?fi|internet|network|connection)(?: .*)?|(?:why is )?(?:my |the )?(?:wi-?fi|internet|network|connection)(?: is)? (?:so |very |too |really )?(?:slow|laggy|bad|sluggish)", @"mejora el wifi",
    @"(?:analy[sz]e|measure)(?: the)?(?: performance|" + PC + @") (?:while|when) (?:i(?:'m)? )?(?:play|playing|work|working|use it|using it|gaming)", @"mide mientras lo uso",
    @"(?:run |do |start )?(?:an? |the )?(?:in[ -]depth|deep|full performance|complete performance)(?: performance)? (?:analysis|scan|check)(?: of" + PC + @")?|(?:analy[sz]e|check)(?: the| my)?(?: performance|" + PC + @") (?:in depth|deeply|thoroughly)|(?:find|look for|what is|what's|where is)(?: the| my)? bottlenecks?.*", @"analisis a fondo",
    @"(?:check|review|inspect|examine|diagnose|look over)(?:" + PC + @"| everything)|(?:do |run )?(?:a |the )?(?:full )?(?:check[ -]?up|health check)|is my (?:pc|computer|laptop) (?:ok|okay|fine|all right)", @"revisa el equipo",
    @"what (?:would|should|do|can) (?:you|i) (?:improve|change|recommend|upgrade)(?: (?:on|in|about|for)" + PC + @")?|how (?:can|do) i improve" + PC, @"que mejorarias",
    @"what(?: is|'s)?(?: program| app| process)?(?: is)?.* (?:using|eating|hogging|taking)(?: up)?(?: the| my| so much| all)*(?: the| my)? (?:memory|ram|cpu|processor|resources)|why is(?: my| the| this| it)?(?: pc| computer| laptop)?(?: so| running| being| very)* (?:slow|sluggish|laggy)", @"que gasta memoria",
    @"(?:you can )?close (.+?) (?:on your own|by yourself|yourself|when (?:memory|ram) (?:is|runs|gets) (?:low|out)|(?:when|if) i(?:'m| am) not using it)", @"cierra $1 por tu cuenta",
    @"(?:optimi[sz]e|tune up)(?:" + PC + @"| windows| performance| memory| ram| everything)|(?:free|clear|clean)(?: up)?(?: the| some| more| my)* (?:ram|memory)|close (?:what|the (?:programs|apps|processes)) i(?:'m not using| don't (?:use|need))", @"optimiza el equipo",
    @"(?:is there |recommend |find |give me |show |what is |what's )?(?:me )?(?:something|anything|an? (?:program|app|version|alternative))? ?(?:lighter|better alternative|alternative|lightweight)(?: alternative)?(?: than| to| for)(?: the)? (.+)", @"algo mas ligero que $1",
    @"(?:show |see |recommend |which )?(?:me )?(?:lighter|light|lightweight) (?:programs|apps).*", @"programas mas ligeros",
    @"(?:speed up|accelerate)(?:" + PC + @"| windows)|make(?: (?:my|the|this) (?:pc|computer|laptop|windows)| it) (?:faster|go faster|run faster)", @"acelera el equipo",
    @"free(?: up)?(?: some| more| disk)* space(?: on.*)?|clean(?: up)?(?: the| my)? disk|what(?: is|'s) (?:taking up|using|filling)(?: up)?(?: the| my| all)*(?: disk)?(?: space| disk).*|(?:delete|clean|clear|remove)(?: the)? (?:temporary|temp|junk) files", @"que ocupa el disco",
    @"(?:what(?: is|'s)|how is|show|check|see)(?: me)?(?: the| my)?(?: cpu| gpu| processor| pc| computer| graphics card)? temperatures?(?: of.*)?|how hot is.*|is (?:my|the) (?:pc|computer|laptop) (?:hot|overheating).*", @"que temperatura tiene",
    @"([\w.+-]{2,30}) (?:uses|eats|takes|is using|is eating|is taking)(?: up)? (?:too much|a lot of|so much)(?: memory| ram)?", @"$1 gasta mucha memoria",
    @"(?:empty|clear|clean)(?: out)?(?: the| my)? (?:recycle bin|bin|trash)", @"vacia la papelera",
    @"how much (?:free )?(?:space|disk|storage|room).*|(?:free|disk) space", @"cuanto espacio queda",
    @"(?:what|which|show|see)(?: me)?(?: programs| apps)?.* (?:start|starts|open|opens|run|runs)(?: up)?(?: on (?:its|their) own| automatically)?(?: when .*| at (?:startup|boot|start)| with windows)|(?:startup|start-up) (?:programs|apps)", @"que arranca solo",
    @"(?:remove|take|disable|stop)(?: the)? (.+?) (?:from|at|on) (?:startup|start-up|boot|starting)|(?:don't|do not) (?:let|open) (.+?) (?:open |start )?(?:at|on) (?:startup|boot)", @"quita $1$2 del inicio",
    @"(?:add|put|open|start)(?: the)? (.+?) (?:to|at|on|in) (?:startup|start-up|boot)", @"pon $1 en el inicio",
    @"close (?:everything|all(?: (?:the|my))?(?: open)?(?: programs| apps| windows)?)", @"cierra todo",
    @"(?:sign|log)(?: me)? (?:out|off)|logout|end(?: the)? session", @"cierra sesion",
    @"(?:close|quit|kill|exit)(?: the)?(?: program| app)? (.+)", @"cierra $1",
    @"(?:uninstall|remove|delete)(?: the)? (?:program|app|game) (.+)|uninstall (?:the )?(?!horizon)(.+)", @"desinstala $1$2",
    @"(?:(?:what|which|show|see|find)(?: are)?(?: me)?(?: the| my)? )?(?:programs|apps|games|software|what).*(?:(?:don't|do not|never|no longer) (?:use|open)|(?:can|could|should) i (?:uninstall|remove|delete)|unused).*", @"ver programas que no uso",
    @"(?:analy[sz]e|check|review)(?: all)?(?: my| the)? (?:programs|apps).*", @"analiza mis programas",
    @"(?:what|which|show|see|list)(?: me)?(?: my| the| all)*(?: installed)? (?:programs|apps)(?: do i have| are installed| have i installed)?(?: installed)?", @"ver programas",
    @"(?:save|use less) (?:battery|power|energy)|(?:" + On + @"(?: the)? )?(?:battery|power|energy)[ -]?(?:saver|saving)(?: mode)?(?: on)?", @"ahorra bateria",
    @"(?:normal|balanced) (?:power|mode|energy)|" + On + @"(?: the)? (?:normal|balanced) (?:power|mode)|(?:set )?power (?:back )?to normal", @"energia normal",
    @"(?:" + On + @"(?: the)? )?(?:maximum|max|full|high|best) (?:power|performance)(?: mode)?", @"pon maxima potencia",
    @"(?:what|which)(?: is| are|'s)?(?: my| the)? ?(?:pc|computer|laptop|processor|cpu|graphics card|gpu|windows version|version of windows|ram|specs|hardware)(?: do i have| have i got| am i (?:using|running)| is this| is it)?|(?:show|tell|see)(?: me)?(?: my| the)*(?: pc| computer)? (?:specs|hardware|components)", @"que ordenador tengo",
    On + @"(?: the| my)? (?:screen|monitor|display) (?:to|at)(?: its| the)? (?:maximum|max|highest|top)(?: refresh rate| hz| speed)?|(?:maximum|max|highest) (?:refresh rate|hz)", @"pon la pantalla al maximo",
    @"(?:how much|how is|what(?: is|'s)|show)(?: the| my| me)*(?: battery).*|battery(?: level| status)?", @"cuanta bateria",
    @"turn(?: off)?(?: the| my)? (?:screen|display|monitor)(?: off)? after (\d{1,3}) min(?:ute)?s?", @"apaga la pantalla a los $1 minutos",
    @"turn off(?: just)?(?: the| my)? (?:screen|display|monitor)|turn(?: the| my)? (?:screen|display|monitor) off", @"apaga la pantalla",
    @"how long has.* (?:been )?(?:on|running|turned on)|up ?time", @"cuanto lleva encendido",
    @"lock(?:" + PC + @"| the screen| my screen)", @"bloquea",
    @"(?:put|send)(?: it|" + PC + @") to sleep|(?:sleep|suspend|hibernate)(?:" + PC + @")", @"suspende",
    @"(?:shut ?down|turn off|power off|switch off)(?: it|" + PC + @") in (\d{1,3}) ?(minute|min|hour)s?", @"apaga en $1 #2",
    @"(?:cancel|abort|stop)(?: the)? (?:shut ?down)|(?:don't|do not) (?:shut ?down|turn off)", @"cancela el apagado",
    @"(?:restart|reboot)(?:" + PC + @"| windows)", @"reinicia",
    @"(?:shut ?down|turn off|power off|switch off)(?: (?:it|everything)|" + PC + @")", @"apaga el equipo",
    @"undo(?: it| that| this)?(?: the)?(?: last)?(?: change| thing)?|(?:put|change) it back|revert(?: it| that)?|go back", @"deshaz",
    @"(?:create|make)(?: me)?(?: an?)? restore point.*", @"crea un punto de restauracion",
    @"(?:update|upgrade) (?:yourself|horizon(?: pc)?)|(?:check for|is there|look for)(?: an?| any)? (?:horizon(?: pc)? updates?|new version|updates? (?:for|of|to) horizon(?: pc)?)(?: of horizon(?: pc)?)?", @"actualizate",
    @"update(?: the)? (?:antivirus|defender)", @"actualiza el antivirus",
    @"(?:update|check for updates|windows updates?)(?: windows|" + PC + @")", @"actualiza windows",
    @"(?:am i|is(?: my| the| this)? (?:pc|computer|laptop)) (?:protected|safe|secure).*|(?:how is |see |check )?(?:my |the )?security", @"estoy protegido",
    @"(?:run |do |start )?(?:an? |the )?full scan|scan (?:everything|the whole (?:disk|pc|computer))", @"analisis completo",
    @"(?:run |do |start )?(?:an? |the )?quick scan|(?:scan|look|check|search)(?:" + PC + @")(?: for)?(?: viruses| virus| malware| threats)|run(?: the| an?)? antivirus", @"busca virus",
    @"(?:what|which|show|see|how many)(?: me)?(?: the)? (?:viruses|threats).*", @"ver virus",
    // aspecto
    @"(?:" + On + @"(?: the)? |make (?:it|everything) |go )?(?:dark|black|night)(?: mode| theme| colou?rs)?(?: on)?|" + Off + @"(?: the)? light (?:mode|theme)", @"modo oscuro",
    @"(?:" + On + @"(?: the)? |make (?:it|everything) |go )?(?:light|white|day)(?: mode| theme| colou?rs)?(?: on)?|" + Off + @"(?: the)? (?:dark|night) (?:mode|theme)", @"modo claro",
    @"(?:change|set|make|use|put)(?: the| it)?(?: accent)?(?: colou?r)?(?: to| in)? (blue|red|green|orange|violet|purple)(?: colou?r)?", @"pon el color #1",
    @"(?:change|set|choose|put)(?: me)?(?: the| my| a| another| new)*(?: desktop)? (?:wallpaper|background).*", @"cambia el fondo",
    @"(?:(?:make|set|use|i want) )?(?:(?:the|my) )?(?:desktop )?(?:(?:bigger|big|large|larger) icons|icons (?:bigger|big|large|larger))", @"pon los iconos grandes",
    @"(?:(?:make|set|use|i want) )?(?:(?:the|my) )?(?:desktop )?(?:(?:medium|normal) icons|icons (?:medium|normal))", @"pon los iconos medianos",
    @"(?:(?:make|set|use|i want) )?(?:(?:the|my) )?(?:desktop )?(?:(?:small|smaller) icons|icons (?:small|smaller))", @"pon los iconos pequenos",
    Off + @"(?: the)? file ?extensions.*", @"oculta las extensiones", On + @"(?: me)?(?: the)? file ?extensions.*", @"muestra las extensiones",
    Off + @"(?: the)? hidden files|hide(?: the)? hidden files", @"oculta los archivos ocultos", On + @"(?: me)?(?: the)? hidden files", @"muestra los archivos ocultos",
    @"make(?: the| it)?(?: text| font| letters| everything)? (?:bigger|larger)|(?:bigger|larger|big|large) (?:text|font|letters)", @"pon la letra mas grande",
    Off + @"(?: the)?(?: top)? island", @"quita la islita", On + @"(?: me)?(?: the)?(?: top)? island", @"pon la islita",
    Off + @"(?: the)? (?:side )?panel", @"quita el panel lateral", On + @"(?: me)?(?: the)? (?:side )?panel", @"pon el panel lateral",
    @"(?:" + On + @"|go back to|return to|bring back)(?: the)? windows (?:task)?bar|" + Off + @"(?: the)? horizon(?: pc)? (?:task)?bar", @"vuelve a la barra de windows",
    On + @"(?: the| your)?(?: horizon(?: pc)?)? (?:task)?bar|" + Off + @"(?: the)? windows (?:task)?bar", @"pon la barra",
    Off + @"(?: the)? animations?", @"quita las animaciones", On + @"(?: the)? animations?", @"pon las animaciones",
    Off + @"(?: the)? (?:warm light|night light|blue light filter)", @"quita la luz calida", @"(?:" + On + @"(?: the)? )?(?:warm light|night light|blue light filter)(?: on)?", @"pon la luz calida",
    @"(?:where is|where's|find|i (?:can't|cannot) (?:see|find)|i(?:'ve)? lost)(?: my| the)? (?:mouse|pointer|cursor)", @"donde esta el raton",
    // el asistente
    @"(?:go away|hide(?: yourself)?|disappear)(?: for a while)?", @"escondete", @"(?:come back|come here|show yourself|appear)|" + On + @"(?: the)? mascot", @"aparece",
    @"(?:get|be|grow|make yourself) (?:bigger|larger)", @"hazte grande", @"(?:get|be|make yourself) smaller|shrink", @"hazte pequeno",
    @"(?:your name is|i(?:'ll| will) call you|be called) ([\w ]{2,20})", @"te llamas $1", @"(?:call me|my name is|my name's) ([\w ]{2,20})", @"me llamo $1",
    @"(?:talk|speak|talk to me|answer out loud|read out loud|turn on(?: your| the)? voice)", @"habla", @"(?:shut up|be quiet|quiet|silence|stop talking|don't (?:talk|speak)|turn off(?: your| the)? voice)", @"callate",
    @"(?:don't (?:warn|notify|tell|disturb|bother) me|stop (?:warning|notifying|bothering) me|no (?:tips|notifications)).*", @"no me avises",
    @"(?:customi[sz]e|personali[sz]e)(?: yourself| the assistant| you)?|change your look", @"personalizate",
    @"(?:clear|delete|forget|erase)(?: the| our| this| everything| all)*(?: conversation| chat| we(?:'ve| have) said)?", @"olvida",
    @"what (?:can|do) you do|help(?: me)?|commands|options|what are you for", @"que puedes hacer", @"who are you|what(?: is|'s) your name|what are you|are you (?:an ai|a robot|chatgpt|copilot|cortana|alexa|siri|claude)|what is horizon(?: pc)?", @"quien eres",
    @"(?:do you|are you) (?:spy|spying|watch|watching|listen|listening|record|recording).*|what do you do with my data.*|do you (?:have|use)(?: the)? internet.*|do you (?:share|send|keep|store) my data.*", @"usas internet",
    @"(?:hi|hello|hey|good (?:morning|afternoon|evening|night)|how are you|what's up)(?: there)?", @"hola", @"(?:thanks|thank you|cheers).*|(?:bye|goodbye|see you(?: later)?)", @"gracias",
    @"(?:how (?:was|has)|summary of|summari[sz]e)(?: the| my| this)? week.*|weekly (?:report|summary)", @"resumen semanal",
    @"what (?:have|did) you (?:done|do|changed?|touched).*|show me what you(?:'ve| have) (?:done|changed).*", @"que has hecho",
    @"(?:what (?:is|does)|what's|explain)(?: the)?(?: windows)? error(?: code)? (.+?)(?: mean)?|(?:.*\b)?error(?: code)? (0x[0-9a-f]{8}|\d{1,5})\b.*", @"error $1$2",
    @"what(?: has|'s) (?:grown|filled up).*", @"que ha crecido en el disco",
    @"(?:who|what|which (?:program|app)|is (?:someone|anyone|anybody))(?: is|'s)? (?:using|watching|listening).*(?:camera|webcam|microphone|mic|me)?", @"quien usa la camara",
    @"translate(?: this| something)?", @"traduce", @"translate (.+)", @"traduce $1",
    @".*(?:windows\.?old|(?:previous|old) (?:version of windows|windows(?: version| installation)?)).*", @"windows viejo", @"(?:.* )?fans?(?: .*)?(?<!\bof)", @"ventiladores",
    @"(?:show |see |open )?(?:me )?(?:the )?(?:first steps|tutorial|welcome)|(?:how|where) do i start", @"primeros pasos", @"(?:what|show|see|list)?(?: me| are)?(?: the| my)? ?(?:keyboard )?shortcuts(?: are there| do i have)?", @"atajos",
    @"(?:take|make|grab)?(?: me)?(?: a)? ?(?:screenshot|screen capture|snip)|capture(?: the| my)? screen", @"haz una captura",
    @"(?:what|tell me)(?: is|'s)?(?: the| what)? ?(?:time|day|date)(?: is it| is it today| is today| it is| today)?(?: now)?", @"que hora es",
    // abrir, buscar e instalar
    @"(?:search|google|look up)(?: on| in)?(?: the)?(?: internet| web| google| online)(?: for)? (.+)|(?:search for|search|look up|look for|google) (.+) (?:on|in)(?: the)? (?:internet|web|google|online)|google (.+)", @"busca en internet $1$2$3",
    @"(?:install|download|get me)(?: me)?(?: the)?(?: program| app| game)? (.+)", @"instala $1",
    @"(?:open|show|go to)(?: me)?(?: the| my)? (downloads|documents|pictures|images|photos|music|videos|desktop|recycle bin|trash)(?: folder)?", @"abre #1",
    @"(?:open|show|see)(?: me)?(?: the)? (network|wi-?fi|sound|volume|calendar)(?: panel)?", @"abre el panel de #1",
    @"am i (?:online|connected).*|is (?:the|my) (?:internet|wi-?fi|network) (?:working|ok|fine|up|down).*|do i have internet", @"hay internet",
    @"open(?: the)?(?: start)? (?:menu|launcher|start)", @"abre el menu",
    @"(?:open|show|go to|take me to)(?: me)?(?: the)? windows settings", @"abre la configuracion de windows",
    @"(?:open|show|see|go to|take me to)(?: me)?(?: the| your| my)?(?: page| section)? ?(settings|options|performance|games|cleanup|personali[sz]ation|security|ai|recovery|islands?|devices|assistant)(?: page| section| settings)?", @"abre la pagina de #1",
    @"(?:find|search(?: for)?|look for|where is|where's)(?: the| my| an?)?(?: file| document| photo| folder)?(?: called| named)? (.{3,60})", @"busca $1",
    @"(?:open|launch|run|start)(?: up)?(?: the)?(?: program| app)? (.+)", @"abre $1",
    // seguir la conversación
    @"(?:yes |ok |okay |sure |well |then )*(?:fix|solve|sort)(?: it| that| this| them| everything)*(?: out)?(?: (?:please|for me|yourself|then))*|(?:yes |ok |okay |sure )*(?:do|optimi[sz]e|improve) (?:it|that|them)(?: (?:please|for me|yourself|all))*|go ahead", @"arreglalo",
    @"(?:yes |ok |okay |sure )*(?:free|clean|clear|delete) (?:it|them|that)(?: up)?(?: (?:all|please))*", @"liberalo", @"(?:yes |ok |okay |sure )*(?:remove|uninstall) (?:it|them|that)(?: (?:all|please))*", @"quitalo", @"(?:yes |ok |okay |sure )*close (?:it|them|that)(?: (?:all|please))*", @"cierralos",
  };
  static readonly Dictionary<string, string> Voces = (@"volume|volumen,sound|volumen,brightness|brillo,second|segundos,minute|minutos,min|minutos,hour|horas,blue|azul,red|rojo,green|verde,orange|naranja,violet|violeta,purple|morado," +
    @"downloads|descargas,documents|documentos,pictures|imagenes,images|imagenes,photos|fotos,music|musica,videos|videos,desktop|escritorio,recycle bin|papelera,trash|papelera,network|red,wifi|wifi,wi-fi|wifi,calendar|calendario," +
    @"settings|ajustes,options|opciones,performance|rendimiento,games|juegos,cleanup|limpieza,personalization|personalizacion,personalisation|personalizacion,security|seguridad,ai|ia,recovery|recuperacion,island|islitas,islands|islitas,devices|dispositivos,assistant|asistente")
    .Split(',').Select(p => p.Split('|')).ToDictionary(p => p[0], p => p[1]);
  static readonly Dictionary<Regex, string> Hechas = Ingles ? Enumerable.Range(0, Reglas.Length / 2).ToDictionary(i => new Regex(@"^(?:" + Reglas[2 * i] + @")$", RegexOptions.CultureInvariant), i => Reglas[2 * i + 1]) : new Dictionary<Regex, string>();

  static string Limpio(string texto) {
    var t = Regex.Replace(Ayuda.Llano(texto ?? @"").Replace('’', '\'').Trim(' ', '?', '.', '!', ','), @"\s+", @" ");
    for (var antes = @""; antes != t; ) {
      antes = t;
      t = Regex.Replace(t, @"^(?:hey|please|ok|okay|so|well|just)[ ,]+(?=\w+ )(?!(?:do|fix|sort|solve|free|clean|clear|delete|remove|uninstall|close) (?:it|that|them)\b)", @"");
      t = Regex.Replace(t, @"^(?:can|could|will|would) you (?:please )?(?!do$)|^(?:i want|i need|i'd like|i would like) (?:you )?to (?!play)", @"");
      t = Regex.Replace(t, @"[ ,]+(?:please|thanks|thank you|for me|now|right now)$", @"");
    }
    t = Regex.Replace(t, @"\bhalf an hour\b", @"30 minutes");
    t = Regex.Replace(t, @"\ban? (?=(?:hour|minute|second)\b)", @"1 ");
    t = Regex.Replace(t, @"\b(" + String.Join(@"|", Decenas) + @")(?:[ -](" + String.Join(@"|", Numeros.Skip(1).Take(9)) + @"))?\b", m => (30 + 10 * Array.IndexOf(Decenas, m.Groups[1].Value) + Math.Max(0, Array.IndexOf(Numeros, m.Groups[2].Value))).ToString());
    // «one» suelto casi nunca es un número («the last one»): solo delante de lo que se cuenta.
    return Regex.Replace(t, @"\b(?:(" + String.Join(@"|", Numeros.Skip(2)) + @")|one(?= (?:hour|minute|second)))\b", m => m.Groups[1].Success ? Array.IndexOf(Numeros, m.Value).ToString() : @"1");
  }

  // La orden en español de lo que se ha dicho en inglés; si no es ninguna, lo mismo que llegó.
  public static string Orden(string texto) {
    if (!Ingles) return texto;
    var t = Limpio(texto);
    var tiempo = Tiempo(t);
    if (tiempo != null) return tiempo;
    foreach (var r in Hechas) {
      var m = r.Key.Match(t);
      if (!m.Success) continue;
      var x = Regex.Replace(r.Value, @"#(\d)", g => { string v; return Voces.TryGetValue(m.Groups[int.Parse(g.Groups[1].Value)].Value, out v) ? v : @""; });
      x = Regex.Replace(x, @"@1:2:3", g => {
        int h = int.Parse(m.Groups[1].Value);
        if (m.Groups[3].Value == @"pm" && h < 12) h += 12; else if (m.Groups[3].Value == @"am" && h == 12) h = 0;
        return h + @":" + (m.Groups[2].Success ? m.Groups[2].Value : @"00");
      });
      if (x.StartsWith(@"apunta ", StringComparison.Ordinal)) return @"apunta " + Regex.Replace(texto.Trim(), @"^\W*(?:please )?(?:note(?: down)?|write down|jot down|take a note)(?: that|:)? ", @"", RegexOptions.IgnoreCase);   // tal como se escribió
      if (x == @"=$1") return Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(m.Groups[1].Value.Replace(@",", @""), @"times", @"*"), @"plus", @"+"), @"minus", @"-"), @"divided by|over", @"/");
      return m.Result(x).Trim();
    }
    return texto;
  }

  static readonly string[] Dias = { @"monday", @"tuesday", @"wednesday", @"thursday", @"friday", @"saturday", @"sunday" }, Lunes = { @"lunes", @"martes", @"miercoles", @"jueves", @"viernes", @"sabado", @"domingo" };
  const string Cuando = @"(?:(?:for |on |over |this |next |the )*(?:day after tomorrow|tomorrow(?: morning| afternoon| evening| night)?|today|tonight|right now|now|this (?:morning|afternoon|evening|week)|weekend|week|next few days|coming days|monday|tuesday|wednesday|thursday|friday|saturday|sunday))";
  static string Momento(string t) {
    int d = Array.FindIndex(Dias, t.Contains);
    return t.Contains(@"day after tomorrow") ? @"pasado manana" : t.Contains(@"tomorrow") ? @"manana" : t.Contains(@"weekend") ? @"el finde" : t.Contains(@"week") || t.Contains(@"days") ? @"esta semana" : d >= 0 ? @"el " + Lunes[d] :
      Regex.IsMatch(t, @"\b(?:today|tonight|now|this)\b") ? @"hoy" : @"";
  }
  // «what's the weather like in Madrid tomorrow», «can I climb Teide on Sunday», «and tomorrow?», «in Madrid».
  static string Tiempo(string t) {
    var sigue = Regex.Match(t, @"^(?:and|what about|how about)(?: (?<c>" + Cuando + @")| (?:in|for|at) (?<x>.+))$");
    if (sigue.Success) return sigue.Groups[@"c"].Success ? @"y " + Momento(t) : @"y en " + sigue.Groups[@"x"].Value;
    var donde = Regex.Match(t, @"^(?:i(?:'m| am| live) |it's )?in ([\w' -]{2,40})$");
    if (donde.Success) return (@"en " + Regex.Replace(donde.Groups[1].Value, @"\b" + Cuando + @"\b", @"").Trim() + @" " + Momento(t)).Trim();
    if (Regex.IsMatch(t, @"\b(?:pc|computer|laptop|graphics|processor|cpu|gpu|disk|horizon|game)\b") ||
      !Regex.IsMatch(t, @"\b(?:weather|forecast)\b|\b(?:will it|is it going to|is it|does it) (?:rain|snow|be (?:hot|cold|sunny|windy|warm)|raining|snowing|hot|cold|sunny|windy|warm)\b|^(?:can|could|should) (?:i|we) (?:climb|hike|go (?:hiking|climbing|skiing|running|to the beach))\b|^is it (?:a )?good (?:day|idea|weather) (?:to|for)\b")) return null;
    var plan = Regex.IsMatch(t, @"\bclimb") ? @" para subir" : Regex.IsMatch(t, @"\b(?:hike|hiking|walk|run|running|ski|skiing|beach|outside|trek)") ? @" para andar" : @"";
    var sitio = Regex.Replace(Regex.Replace(t, @"\b" + Cuando + @"\b", @" "), @"\s+", @" ").Trim();
    var en = Regex.Match(sitio, @"\b(?:in|at|climb|climbing|hike|hike up|near) (?:up )?(?!(?:the )?(?:beach|mountains?|street|outside)\b)([\w' -]{2,40}?)(?: (?:like|be|to|for) ?.*)?$");
    return (en.Success ? @"el tiempo en " + en.Groups[1].Value.Trim() : @"que tiempo hace") + (Momento(t).Length > 0 ? @" " + Momento(t) : @"") + (en.Success ? plan : @"");
  }

  // Para saber de qué va una pregunta: las palabras que cuentan, en español.
  static readonly string[] Temas = { @"\b(?:my|mine)\b", @"mi", @"\bi have\b", @"tengo", @"\b(?:pc|computer|laptop|machine)\b", @"ordenador", @"\b(?:slow\w*|lag\w*|stutter\w*|sluggish)\b", @"lento", @"\b(?:uses|using|eats|eating|consum\w*)\b", @"gasta", @"\bmemory\b", @"memoria", @"\bprocessor\b", @"procesador", @"\bgraphics(?: card)?\b|\bgpu\b", @"grafica",
    @"\b(?:disk|drive|ssd)\b", @"disco", @"\b(?:space|storage|room)\b", @"espacio", @"\btemperatures?\b", @"temperatura", @"\b(?:hot|overheat\w*)\b", @"calienta", @"\bfans?\b", @"ventilador", @"\b(?:programs?|apps?)\b", @"programas", @"\b(?:components?|parts|specs|hardware)\b", @"componentes", @"\b(?:screen|monitor|display)\b", @"pantalla",
    @"\b(?:improve|better|upgrade)\b", @"mejorar", @"\b(?:recommend|suggest|advise)\w*\b", @"recomienda", @"\bwould you\b", @"harias", @"\b(?:games?|gaming|play)\b", @"juego", @"\b(?:security|protected|safe)\b", @"seguridad", @"\bfirewall\b", @"cortafuegos", @"\bthreats?\b", @"amenaza", @"\b(?:startup|boot)\b", @"arranque", @"\bperformance\b", @"rendimiento", @"\bpowerful\b", @"potente", @"\bbuy\b", @"comprar",
    @"\blight(?:er|weight)\b", @"ligero", @"^\W*(?:what is|what's|what are)\b(?! (?:my|the best))", @"que es", @"^\W*how does\b", @"como funciona", @"\bthis\b", @"este", @"\bhere\b", @"aqui" };
  public static string DeQue(string texto) {
    if (!Ingles) return texto;
    var t = Ayuda.Llano(texto).Replace('’', '\'');
    for (int i = 0; i < Temas.Length; i += 2) t = Regex.Replace(t, Temas[i], Temas[i + 1]);
    return t;
  }

  // Con qué palabras se pregunta en inglés por cada guía de Ayuda.Guias, en el mismo orden.
  public static readonly string[] Guias = {
    @"(turns? off|shuts? down|restarts?|reboots?|crash\w*|freez\w*).*(by itself|on its own|randomly|suddenly)|blue screen",
    @"(screen|image|display).*(flicker\w*|shak\w*|strange|weird|lines|stripes)",
    @"(e-?mail|message|link|sms|text|call).*(fake|trust|danger\w*|suspicious|scam|weird)|phishing|scam",
    @"(password).*(safe|secure|strong|good|stolen|leaked)",
    @"(back).?(up)|save my (stuff|files|things)",
    @"(wi-?fi|network).*(\bbar\b|hotel|public|airport|cafe|coffee|safe|secure)",
    @"(page|website|site|web|shop|store).*(safe|secure|trust\w*|fake|reliable|danger\w*)",
    @"(delet\w*|remov\w*|eras\w*).*(system32|windows folder|registry|system files)",
    @"(history|cookies|cache).*(browser|chrome|edge|firefox|internet)|(delet\w*|clear\w*|clean\w*).*(history|cookies)",
    @"wi-?fi|internet|\bnetwork\b|connection",
    @"bluetooth|\bpair\w*|headphones?|earbuds|headset|controller",
    @"\bsound\b|volume|speakers?|can't hear|audio",
    @"microphone|\bmic\b|can't hear me",
    @"camera|webcam",
    @"printer|\bprint\w*|scanner",
    @"\bupdat\w*",
    @"password|\bpin\b|\baccount\b",
    @"screenshot|snip\w*|capture",
    @"\beject\w*|(remove|unplug|disconnect).*(usb|flash drive|pendrive|external)",
    @"\bvpn\b",
    @"clipboard|\bcopy|\bpaste|copied",
    @"(uninstall|remove|delete|get rid).*(program|app|application|game)",
    @"\bslow\w*|\bfast\w*|speed up|takes (long|ages|forever)|optimi[sz]\w*|performance",
    @"\bspace\b|disk( is)?( full)?|\bdrive\b|storage|clean up|temporary",
    @"startup|start-up|at boot|open by (itself|themselves)|automatic\w* start",
    @"background|wallpaper|\bdark\b|\blight\b|colou?r|\btheme\b",
    @"brightness|resolution|screen size",
    @"\bfonts?\b|text.*(big|small|larg)|too small|\bzoom\b",
    @"magnif\w*|can't see|vision|accessib\w*|narrator",
    @"\bmouse\b|pointer|cursor",
    @"battery|\bcharg\w*",
    @"language|keyboard|symbols",
    @"\btime\b|\bdate\b|\bclock\b",
    @"virus\w*|antivirus|threat|security|\bhack\w*",
    @"\bfrozen\b|not responding|\bstuck\b|close a program|\bhang\w*",
    @"recycle bin|\brecover\b|deleted by (mistake|accident)|undelete",
    @"shut ?down|\brestart\b|\bsleep\b|sign out|turn off (the|my) (pc|computer)",
    @"shortcuts?|key combinations?",
    @"(remove|uninstall|go back|return|get rid).*(horizon|windows (task)?bar|as before|how it was)",
    @"(customi[sz]e|change|move|place|configure|put).*(\b(task)?bar\b|island|side panel)",
    @"downloads?\b|where (is|are)|\bfiles?\b|documents?|\bphotos?\b|can't find",
    @"\binstall\b|get (an? )?(program|app|game)",
    @"notifications?|do not disturb|\bfocus\b",
    @"second (screen|monitor)|two (screens|monitors)|\bmonitor\b|projector|duplicate (the |my )?screen",
    @"\bzip\b|(un)?compress|\bextract\b|\brar\b",
    @"\bpdf\b",
    @"\brename\b|new folder|(create|make) (a )?folder|move (a |the )?(file|folder)",
    @"windows? (side by side|next to each other|together)|split( the)? screen",
    @"\bgames?\b|\bplay\b|gaming|\bfps\b",
  };
}
