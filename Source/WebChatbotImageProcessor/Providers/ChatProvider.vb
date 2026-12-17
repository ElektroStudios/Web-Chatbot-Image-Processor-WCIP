#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " ChatProvider "

''' <summary>Identifies the selected chatbot provider.</summary>
Public Enum ChatProvider
    ''' <summary>Uses Google Gemini and its dedicated application data.</summary>
    Gemini = 0
    ''' <summary>Uses OpenAI ChatGPT and its dedicated application data.</summary>
    ChatGPT = 1
    ''' <summary>Uses the dedicated Grok profile and data.</summary>
    Grok = 2
    ''' <summary>Uses the dedicated Meta AI profile and data.</summary>
    MetaAI = 3
End Enum

#End Region
