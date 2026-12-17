#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " ProviderWorkflow "

''' <summary>Identifies the implemented browser workflow, independently of the provider's identity.</summary>
Friend Enum ProviderWorkflow
    ''' <summary>Browser sign-in and selector recording only; no automated submissions.</summary>
    CalibrationOnly
    ''' <summary>Uses the existing Gemini workflow.</summary>
    Gemini
    ''' <summary>Uses the existing ChatGPT workflow.</summary>
    ChatGPT
    ''' <summary>Uses the shared direct image download workflow.</summary>
    DirectImage
End Enum

#End Region
