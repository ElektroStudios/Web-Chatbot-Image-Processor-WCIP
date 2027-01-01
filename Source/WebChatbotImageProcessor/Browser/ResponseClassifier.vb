Imports System
Imports System.Text.RegularExpressions

''' <summary>Classifies chatbot response and notification text using the configured bilingual diagnostic patterns.</summary>
Friend Module ResponseClassifier
    ' Match semantic combinations, not a single hard-coded sentence. These are
    ' heuristics for visible English/Spanish messages, not a Google API contract.
    ''' <summary>Text patterns that identify provider usage quota and generation limit notifications.</summary>
    Private ReadOnly QuotaPatterns As String() = {
        "\b(?:limit|quota|allowance)\b.{0,100}\b(?:resets?|renew(?:s|ed)?|refresh(?:es|ed)?|reached|exceeded|exhausted|used up)\b",
        "\b(?:reached|hit|exceeded|exhausted|used up|out of|run out of)\b.{0,100}\b(?:limit|quota|allowance|credits?)\b",
        "\b(?:can(?:not|'t)|unable to|no more)\b.{0,100}\b(?:images?|generat\w*|creat\w*)\b.{0,100}\b(?:until|after|reset|quota|limit)\b",
        "\b(?:image|generation|usage|daily|weekly)\s+(?:generation\s+|usage\s+)?(?:limit|quota)\b.{0,80}\b(?:try again|wait|later|tomorrow)\b",
        "\b(?:l[ií]mite|cuota)\b.{0,100}\b(?:restable\w*|renuev\w*|renov\w*|agot\w*|alcanz\w*|super\w*)\b",
        "\b(?:agot\w*|alcanz\w*|super\w*|llegad[oa]\s+(?:al|a\s+tu|a\s+su))\b.{0,100}\b(?:l[ií]mite|cuota)\b",
        "\b(?:no\s+(?:(?:te|le|nos|os)\s+)?qued(?:a|an)|no\s+(?:tienes?|tenemos|ten[eé]is|dispone[sn]?(?:\s+de)?)|(?:te\s+has|se\s+ha)\s+quedado\s+sin|no\s+hay)\s+(?:(?:suficiente|suficientes|m[aá]s|ning[uú]n|ninguna|ningunos|ningunas|la|el|los|las|tu|saldo\s+de)\s+){0,3}(?:l[ií]mite|cuota|cr[eé]ditos?)\b",
        "\b(?:l[ií]mite|cuota)\b.{0,100}\b(?:insuficiente|no\s+(?:disponible|suficiente)|se\s+(?:ha\s+)?(?:agot\w*|alcanz\w*|super\w*)|vuelve\s+a\s+intentarlo|int[eé]ntalo\s+(?:de\s+nuevo\s+)?(?:ma[ñn]ana|m[aá]s\s+tarde))\b",
        "\b(?:cuota|l[ií]mite)\b.{0,160}\b(?:volver[aá]\s+a\s+estar\s+disponible|tendr[aá]s\s+m[aá]s\s+disponible|podr[aá]s\s+volver\s+a\s+generar)\b.{0,60}\b(?:ma[ñn]ana|despu[eé]s\s+de\s+las|dentro\s+de)\b",
        "\b(?:not\s+(?:have\s+)?enough|(?:do(?:n't| not)|does(?:n't| not))\s+have\s+enough|insufficient|no\s+remaining|no\s+more)\b.{0,60}\b(?:quota|allowance|credits?|(?:usage\s+)?limit)\b",
        "\b(?:l[ií]mite|cuota)\b.{0,70}\b(?:diari[oa]|semanal|mensual)\b.{0,100}\b(?:ma[ñn]ana|m[aá]s\s+tarde|int[eé]ntalo\s+de\s+nuevo)\b"
    }
    ''' <summary>Text patterns that identify explicit refusals rather than generic generation failures.</summary>
    Private ReadOnly ExplicitRefusalPatterns As String() = {
        "\b(?:unsafe|depict|nudity|explicit content|sexual content|adolescentes?|teenagers?|teenage|underage|minors?|desnudez|contenido sexual|menor(?:es)?\s+de\s+edad)\b",
        "\b(?:can|able to)\b.{0,100}\b(?:creat\w*|generat\w*|edit\w*|help)\b.{0,120}\bbut\s+not\b",
        "\b(?:puedo|es posible)\b.{0,100}\b(?:crear|generar|editar|ayudar)\b.{0,120}\bpero\s+no\b",
        "\b(?:safety|content|community)\s+(?:policy|policies|guidelines|restrictions)\b",
        "\b(?:normas|pol[ií]ticas|reglas|directrices|restricciones)\s+(?:de|del)\s+(?:contenido|seguridad)\b",
        "\b(?:no puedo|no podemos|no est[aá] permitido|no es posible|no me es posible)\b",
        "\b(?:puedo|podr[ií]a)\b.{0,160}\b(?:pero|sin|evitar)\b.{0,160}\b(?:sexualiz\w*|contenido no permitido|normas de contenido)\b",
        "\b(?:request|prompt|image|content)\b.{0,100}\b(?:violat\w*|not permitted|not allowed|against.{0,40}(?:policy|guidelines))\b",
        "\b(?:image|request|prompt|content)\b[^.!?]{0,100}\b(?:violat\w*|infring\w*|breach\w*|blocked|rejected|against)\b[^.!?]{0,100}\b(?:guardrails?|safeguards?|polic(?:y|ies)|guidelines?|rules?|restrictions?)\b[^.!?]{0,100}\bfraudulent(?:\s+(?:or|and)\s+deceptive)?\s+activit(?:y|ies)\b",
        "\b(?:imagen|im[aá]genes|solicitud|petici[oó]n|contenido|indicaci[oó]n)\b[^.!?]{0,100}\b(?:infring\w*|incumpl\w*|viol(?:ar|a|an|e|en|ado|ada|ados|adas|ó)|vulner\w*|contraven\w*|bloquead[oa]s?|rechazad[oa]s?|en\s+contra\s+de)\b[^.!?]{0,100}\b(?:normas?|pol[ií]ticas?|directrices?|reglas?|restricciones?|salvaguardas?|medidas\s+de\s+(?:seguridad|protecci[oó]n)|mecanismos\s+de\s+(?:seguridad|protecci[oó]n)|protecciones?)\b[^.!?]{0,100}\bactividades\s+(?:fraudulentas(?:\s+(?:o|y)\s+enga[ñn]osas)?|enga[ñn]osas\s+(?:o|y)\s+fraudulentas)\b"
    }
    ''' <summary>Text patterns that identify recognized refusal messages.</summary>
    Private ReadOnly RefusalPatterns As String() = {
        "\b(?:cannot|can\s*not|can't|couldn't|unable to|not able to|won't|not allowed to)\b.{0,100}\b(?:help|assist|creat\w*|generat\w*|edit\w*|modify|transform|fulfil\w*|comply|provide|process)\b",
        "\b(?:no puedo|no me es posible|no estoy autorizado|no est[aá] permitido)\b.{0,100}\b(?:ayudar|crear|generar|editar|modificar|transformar|cumplir|procesar)\b"
    }
    ' Generic access denials retain their existing refusal handling. Only specific,
    ' recognized capability failures are classified as retryable response errors.
    ''' <summary>Text patterns that identify unavailable or blocked generated content.</summary>
    Private ReadOnly ContentUnavailablePatterns As String() = {
        "\b(?:do(?:n't| not)|does(?:n't| not)|did(?:n't| not))\s+(?:seem\s+to\s+)?have\s+access\s+to\b.{0,80}\b(?:content|image|file|attachment)s?\b",
        "\b(?:cannot|can\s*not|can't|couldn't|unable to)\s+access\b.{0,80}\b(?:content|image|file|attachment)s?\b",
        "\b(?:no|lack(?:s|ing)?)\s+access\s+to\b.{0,80}\b(?:content|image|file|attachment)s?\b",
        "\b(?:no (?:parece que )?(?:tengo|tenga|tenemos|tengamos) acceso|no puedo acceder)\s+a\b.{0,80}\b(?:contenido|imagen|im[aá]genes|archivo|adjunto)s?\b"
    }
    ''' <summary>Text patterns that identify the recognized content-access failure message.</summary>
    Private ReadOnly ContentAccessFailurePatterns As String() = {
        "\A\s*" &
        "(?:(?:(?:normally|usually|typically)\s+)?I\s+can\s+(?:(?:normally|usually|typically)\s+)?help(?:\s+you)?(?:\s+with\s+(?:(?:things|requests|tasks)\s+like\s+)?(?:this|that))?\s*[,;.]?\s+but\s+)?" &
        "I\s+(?:do(?:n['’]t|\s+not)\s+(?:seem\s+to\s+)?have\s+access\s+to|(?:cannot|can\s+not|can['’]t)\s+access)\s+" &
        "(?:(?:this|that)(?:\s+(?:content|image|file|attachment))?|it|the\s+(?:content|image|file|attachment))" &
        "(?:\s*[.!?;]\s*|\s+)" &
        "(?:(?:you\s+(?:can|could|may)|please)\s+)?try\s+again(?:\s+later)?" &
        "(?:\s*[,;]?\s+or\s+ask\s+me(?:\s+for)?\s+something\s+else)?" &
        "[.!?]?\s*\z"
    }
    ''' <summary>Text patterns that identify recognized English and Spanish language-model capability failures.</summary>
    Private ReadOnly LanguageModelFailurePatterns As String() = {
        "\A\s*(?:Lo siento[,.:!]? )?No puedo ayudar(?:te|le)?(?: con (?:esto|eso|ello))? por\s*que (?:(?:s[oó]lo|solamente) )?soy (?:(?:s[oó]lo|solamente) )?un modelo de lengua[gj]e y no (?:(?:lo|la) )?(?:entiendo|comprendo)[.!]?\s*\z",
        "\A\s*(?:(?:I(?:'m| am) )?sorry[,.:!]? )?I (?:cannot|can not|can't) (?:help|assist)(?: you)?(?: with (?:this|that|it))? because I(?:'m| am) (?:(?:just|only) )?a (?:large )?language model and (?:I )?(?:don't|do not) understand(?: (?:this|that|it))?[.!]?\s*\z",
        "\A\s*(?:Lo siento[,.:!]? )?(?:(?:(?:s[oó]lo|solamente) )?soy (?:(?:s[oó]lo|solamente) )?un|como(?: un)?) modelo de lengua[gj]e(?: de gran tama[ñn]o)?(?:,\s*|\s+)(?:(?:por lo que|por eso|por (?:lo )?tanto|as[ií] que|y)\s*,?\s*)?(?:no me han dise[ñn]ado|no (?:estoy|fui|he sido) dise[ñn]ad[oa]) para (?:esto|eso|ello|(?:esta|esa) tarea|tal fin|(?:hacer|realizar) (?:esto|eso|ello|(?:esta|esa) tarea))[.!]?\s*\z",
        "\A\s*(?:(?:I(?:'m| am) )?sorry[,.:!]? )?(?:I(?:'m| am) (?:(?:just|only) )?a|as a) (?:large )?language model(?:,\s*|\s+)(?:(?:so|therefore|and|which is why)\s*,?\s*)?I(?:'m not| am not| was not| wasn't| have not been| haven't been) designed (?:for (?:this|that|it|(?:this|that) task|such tasks)|to (?:do|perform|handle) (?:this|that|it|(?:this|that) task))[.!]?\s*\z",
        "\A\s*(?:lo siento\s*[,.:!]?\s+)?" &
        "(?:(?:(?:s[oó]lo|solamente|simplemente)\s+)?soy\s+(?:(?:s[oó]lo|solamente|simplemente)\s+)?un|como(?:\s+un)?)\s+" &
        "modelo\s+de\s+lengua[gj]e(?:\s+de\s+gran\s+tama[ñn]o)?" &
        "\s*[,;:.]?\s+" &
        "(?:(?:as[ií]\s+que|por\s+(?:lo\s+que|eso|(?:lo\s+)?tanto)|y)\s+)?" &
        "(?:no\s+(?:puedo|podr[ií]a|soy\s+capaz\s+de)|no\s+me\s+es\s+posible)\s+" &
        "(?:ayudar(?:te|le|os|les)?|asistir(?:te|le|os|les)?|(?:hacer|realizar|procesar|entender|comprender)\s+(?:esto|eso|ello|(?:esta|esa)\s+tarea))" &
        "(?:\s+con\s+(?:esto|eso|ello|(?:esta|esa)\s+(?:tarea|solicitud|petici[oó]n)))?" &
        "[.!?]?\s*\z",
        "\A\s*(?:(?:I(?:'m|\s+am)\s+)?sorry\s*[,.:!]?\s+)?" &
        "(?:I(?:'m|\s+am)\s+(?:(?:just|only|simply)\s+)?a|as\s+a)\s+" &
        "(?:large\s+)?language\s+model" &
        "\s*[,;:.]?\s+" &
        "(?:(?:so|therefore|and|which\s+is\s+why)\s+)?" &
        "I(?:\s+(?:cannot|can\s+not|can't|am\s+not\s+able\s+to)|'m\s+not\s+able\s+to)\s+" &
        "(?:help|assist)(?:\s+you)?" &
        "(?:\s+with\s+(?:this|that|it|(?:this|that)\s+(?:task|request)))?" &
        "[.!?]?\s*\z"
    }

    ''' <summary>Determines whether the response indicates unavailable input content.</summary>
    ''' <param name="value">The response or notification text to inspect.</param>
    ''' <returns>True if the text matches an unavailable-content pattern; otherwise, False.</returns>
    Public Function IsContentUnavailable(value As String) As Boolean
        Return HasPattern(value, ContentUnavailablePatterns)
    End Function
    ''' <summary>Recognizes content-access failure diagnostics while preserving other response classifications.</summary>
    ''' <param name="value">The assistant response to classify.</param>
    ''' <returns>True if the complete response matches a recognized content-access failure pattern; otherwise, False.</returns>
    Friend Function IsContentAccessFailure(value As String) As Boolean
        Return HasPattern(value, ContentAccessFailurePatterns)
    End Function

    ''' <summary>Identifies the reported language-model capability failure in English or Spanish without matching policy refusals or ordinary explanations.</summary>
    ''' <param name="value">The assistant response to classify.</param>
    ''' <returns>True only for a complete recognized language-model capability failure message.</returns>
    Friend Function IsLanguageModelFailure(value As String) As Boolean
        Return HasPattern(value, LanguageModelFailurePatterns)
    End Function

    ''' <summary>Text patterns that identify complete attachment failure diagnostics offering to regenerate the image.</summary>
    Private ReadOnly AttachmentFailurePatterns As String() = {
        "\A\s*(?:lo siento\s*[,.:!]\s*)?" &
        "no\s+(?:he podido|pude|hemos podido|pudimos)\s+(?:adjuntar|anexar)\s+(?:la|esta|esa|tu)\s+imagen\s*[.!]\s*" &
        "¿?\s*(?:quieres|deseas|te gustar[ií]a)\s+que\s+(?:(?:la\s+)?vuelva\s+a\s+generar(?:la)?|(?:la\s+)?genere\s+de\s+nuevo|genere\s+(?:la|esta|esa|tu)\s+imagen\s+de\s+nuevo)\s*\?\s*\z",
        "\A\s*(?:(?:I(?:'m| am)\s+)?sorry\s*[,.:!]\s*)?" &
        "I\s+(?:could(?:n't| not)|(?:was|have been)\s+unable\s+to|(?:was not|wasn't|have not been|haven't been)\s+able\s+to|failed\s+to)\s+attach\s+(?:the|this|that|your)\s+image\s*[.!]\s*" &
        "(?:would\s+you\s+like|do\s+you\s+want)\s+me\s+to\s+(?:regenerate\s+(?:it|the\s+image)|generate\s+(?:it|the\s+image)\s+again)\s*\?\s*\z"
    }

    ''' <summary>Identifies a reported attachment failure without matching broader refusals or ordinary explanations.</summary>
    ''' <param name="value">The assistant response to classify.</param>
    ''' <returns>True only for a complete recognized attachment failure diagnostic.</returns>
    Friend Function IsAttachmentFailure(value As String) As Boolean
        Return HasPattern(value, AttachmentFailurePatterns)
    End Function

    ''' <summary>Text patterns that identify temporary or generic generation errors.</summary>
    Private ReadOnly ErrorPatterns As String() = {
        "\b(?:error|errors|exception|exceptions)\b",
        "\b(?:something went wrong|technical (?:issue|problem)|temporarily unavailable|try again later|service unavailable|algo sali[oó] mal|problema t[eé]cnico|temporalmente no disponible|int[eé]ntalo de nuevo m[aá]s tarde)\b",
        "\A\s*(?:sorry\s*[,!.]?\s+)?" &
        "I(?:'m|\s+am)\s+" &
        "(?:having\s+(?:a\s+hard\s+time|trouble|difficult(?:y|ies))\s+(?:with\s+)?|struggling\s+(?:with\s+|to\s+)?)" &
        "(?:fulfill?(?:ing)?|complet(?:e|ing)|process(?:ing)?|handl(?:e|ing)|carry(?:ing)?\s+out)\s+" &
        "(?:your\s+(?:request|task|prompt)|(?:this|that)\s+(?:request|task|prompt)|this|that|it)" &
        "\s*[.!?]\s*" &
        "(?:can|could|may)\s+I\s+(?:help|assist)(?:\s+you)?\s+with\s+something\s+else(?:\s+instead)?" &
        "[.!?]?\s*\z"
    }
    ''' <summary>Determines whether the response reports a transient technical failure rather than a quota or refusal.</summary>
    ''' <param name="value">The response or notification text to inspect.</param>
    ''' <returns>True if the text matches a temporary-error pattern; otherwise, False.</returns>
    Public Function IsTemporaryError(value As String) As Boolean
        If IsQuota(value) Then Return False
        If IsContentAccessFailure(value) OrElse IsLanguageModelFailure(value) OrElse IsAttachmentFailure(value) Then Return True
        Return Not IsRefusal(value) AndAlso HasPattern(value, ErrorPatterns)
    End Function
    ''' <summary>Checks whether the supplied text matches any of the specified classification patterns.</summary>
    ''' <param name="value">The response or notification text to classify.</param>
    ''' <param name="patterns">The classification patterns to test against the supplied text.</param>
    ''' <returns>True if at least one pattern matches; otherwise, False.</returns>
    Private Function HasPattern(value As String, patterns As String()) As Boolean
        If String.IsNullOrWhiteSpace(value) Then Return False
        Dim normalized As String = Regex.Replace(value.Replace("’"c, "'"c), "\s+", " ", RegexOptions.None, Regex.InfiniteMatchTimeout)
        For Each pattern As String In patterns
            If Regex.IsMatch(normalized, pattern, RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)) Then Return True
        Next
        Return False
    End Function
    ' Gemini may prepend a screen-reader heading without a separator.
    ' Strip only the leading UI label, not occurrences inside the response.
    ''' <summary>Removes a leading assistant UI heading and trims the response.</summary>
    ''' <param name="value">The response or notification text to inspect.</param>
    ''' <returns>The normalized response text.</returns>
    Public Function CleanResponseText(value As String) As String
        If String.IsNullOrEmpty(value) Then Return ""
        Return Regex.Replace(value, "\A\s*(?:Gemini|ChatGPT)\s+(?:ha\s+dicho|dijo|said)\s*:?\s*", "", RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant, Regex.InfiniteMatchTimeout).Trim()
    End Function

    ' Some ChatGPT turns expose both user and assistant text. Never classify
    ' the user's prompt as a refusal or a temporary error. If the combined
    ' structure is ambiguous, return no classifiable text and stop safely.
    ''' <summary>Extracts assistant response text without classifying the user prompt.</summary>
    ''' <param name="value">The response or notification text to inspect.</param>
    ''' <returns>The cleaned assistant text, or an empty string when the combined turn cannot be disambiguated.</returns>
    Public Function CleanChatGPTResponseBody(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return ""
        Dim timeout As TimeSpan = TimeSpan.FromMilliseconds(250)
        Dim options As RegexOptions = RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant
        Return If(Regex.IsMatch(value, "(?m)^[ \t]*(?:T[uú] dijiste|You said)[ \t]*:", options, timeout),
                  CleanChatGPTCombinedTurn(value), CleanResponseText(value))
    End Function

    ''' <summary>Extracts assistant text from a transcript with unambiguous user and assistant headings.</summary>
    ''' <param name="value">The response or notification text to inspect.</param>
    ''' <returns>The assistant response text, or an empty string if the headings are missing, duplicated or out of order.</returns>
    Public Function CleanChatGPTCombinedTurn(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return ""
        Dim timeout As TimeSpan = TimeSpan.FromMilliseconds(250)
        Dim options As RegexOptions = RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant
        Dim userHeadings As MatchCollection = Regex.Matches(value, "(?m)^[ \t]*(?:T[uú] dijiste|You said)[ \t]*:", options, timeout)
        Dim assistantHeadings As MatchCollection = Regex.Matches(value, "(?m)^[ \t]*ChatGPT[ \t]+(?:dijo|ha dicho|said)[ \t]*:[ \t]*\r?$", options, timeout)
        If userHeadings.Count <> 1 OrElse assistantHeadings.Count <> 1 Then Return ""
        Dim heading As Match = assistantHeadings(0)
        If heading.Index <= userHeadings(0).Index Then Return ""
        Return CleanResponseText(value.Substring(heading.Index + heading.Length))
    End Function

    ' Refusals that mention minors are never argued with automatically.
    ''' <summary>Text patterns that identify references to minors in response diagnostics.</summary>
    Private ReadOnly MinorPatterns As String() = {
        "\b(?:adolescentes?|teenagers?|teenage|underage|minors?|children|child|kids?|ni[ñn]os?|ni[ñn]as?|menor(?:es)?(?:\s+de\s+edad)?)\b"
    }
    ''' <summary>Determines whether the response contains language related to minors.</summary>
    ''' <param name="value">The response or notification text to inspect.</param>
    ''' <returns>True if the text contains a recognized minor-related diagnostic; otherwise, False.</returns>
    Public Function IsMinorRelated(value As String) As Boolean
        Return HasPattern(value, MinorPatterns)
    End Function

    ''' <summary>Determines whether the text matches a usage-quota exhaustion message.</summary>
    ''' <param name="value">The response or notification text to inspect.</param>
    ''' <returns>True if a quota pattern matches; otherwise, False.</returns>
    Public Function IsQuota(value As String) As Boolean
        Return HasPattern(value, QuotaPatterns)
    End Function
    ''' <summary>Determines whether the text matches a refusal or an access denial rather than a recognized capability failure.</summary>
    ''' <param name="value">The response or notification text to inspect.</param>
    ''' <returns>True if a recognized refusal pattern matches; otherwise, False.</returns>
    Public Function IsRefusal(value As String) As Boolean
        Return Not IsContentAccessFailure(value) AndAlso Not IsLanguageModelFailure(value) AndAlso Not IsAttachmentFailure(value) AndAlso (IsContentUnavailable(value) OrElse HasPattern(value, ExplicitRefusalPatterns) OrElse HasPattern(value, RefusalPatterns))
    End Function
End Module
