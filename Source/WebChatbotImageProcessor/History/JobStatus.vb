#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " JobStatus "

''' <summary>Represents the processing state of an image job.</summary>
Public Enum JobStatus
    ''' <summary>The image is eligible for queue processing.</summary>
    Pending
    ''' <summary>The request is being submitted to the chatbot.</summary>
    Sending
    ''' <summary>The request was sent and its response is being monitored.</summary>
    Submitted
    ''' <summary>Processing has completed successfully.</summary>
    Completed
    ''' <summary>The chatbot declined the image request.</summary>
    Rejected
    ''' <summary>The provider reported that the applicable usage quota was exhausted.</summary>
    QuotaExceeded
    ''' <summary>Legacy state retained for JSON compatibility and converted to Failed when loaded.</summary>
    NeedsReview ' Legacy JSON compatibility; converted to Failed on load.
    ''' <summary>Processing failed and requires review or an explicit retry.</summary>
    Failed
    ''' <summary>The provider reported an error that may be temporary.</summary>
    TemporaryError
    ''' <summary>An image was generated but the remaining download or completion steps have not finished.</summary>
    Generated
    ''' <summary>The generated image was saved but the original still needs to be moved.</summary>
    MovePending
End Enum

#End Region
