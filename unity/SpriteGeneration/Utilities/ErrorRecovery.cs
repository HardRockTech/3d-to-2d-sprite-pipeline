using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

namespace SpriteGeneration.Utilities
{
    /// <summary>
    /// Handles error recovery and retry logic during sprite generation
    /// </summary>
    public class ErrorRecovery : MonoBehaviour
    {
        [Header("Retry Settings")]
        [SerializeField] private int maxRetries = 3;
        [SerializeField] private float retryDelay = 1f;
        [SerializeField] private bool enableAutoRecovery = true;

        [Header("Checkpoint Settings")]
        [SerializeField] private bool enableCheckpoints = true;
        [SerializeField] private string checkpointPath = "SpriteGenCheckpoints";

        private Dictionary<string, int> retryCounters;
        private List<ErrorLog> errorLogs;
        private CheckpointData lastCheckpoint;

        /// <summary>
        /// Error log entry
        /// </summary>
        [System.Serializable]
        public class ErrorLog
        {
            public DateTime timestamp;
            public string errorType;
            public string errorMessage;
            public string stackTrace;
            public string context;

            public ErrorLog(string type, string message, string trace, string ctx)
            {
                timestamp = DateTime.Now;
                errorType = type;
                errorMessage = message;
                stackTrace = trace;
                context = ctx;
            }
        }

        /// <summary>
        /// Checkpoint data for resuming
        /// </summary>
        [System.Serializable]
        public class CheckpointData
        {
            public string bodyID;
            public string groupName;
            public string animationName;
            public int directionIndex;
            public int frameIndex;
            public DateTime timestamp;

            public string GetKey()
            {
                return $"{bodyID}_{groupName}_{animationName}_{directionIndex}_{frameIndex}";
            }
        }

        private void Awake()
        {
            retryCounters = new Dictionary<string, int>();
            errorLogs = new List<ErrorLog>();
        }

        /// <summary>
        /// Try to execute an operation with retry logic
        /// </summary>
        public IEnumerator TryExecute(Func<IEnumerator> operation, string operationName)
        {
            if (!retryCounters.ContainsKey(operationName))
            {
                retryCounters[operationName] = 0;
            }

            bool success = false;
            Exception lastException = null;

            while (retryCounters[operationName] < maxRetries && !success)
            {
                // Execute the operation and capture any exceptions
                bool operationFailed = false;
                Exception currentException = null;

                // Try to execute the operation
                IEnumerator operationEnumerator = null;
                try
                {
                    operationEnumerator = operation();
                }
                catch (Exception e)
                {
                    operationFailed = true;
                    currentException = e;
                }

                // If we got an enumerator, execute it
                if (!operationFailed && operationEnumerator != null)
                {
                    while (true)
                    {
                        bool hasNext = false;
                        try
                        {
                            hasNext = operationEnumerator.MoveNext();
                        }
                        catch (Exception e)
                        {
                            operationFailed = true;
                            currentException = e;
                            break;
                        }

                        if (!hasNext)
                        {
                            success = true;
                            break;
                        }

                        yield return operationEnumerator.Current;
                    }
                }

                // Handle any failures
                if (operationFailed && currentException != null)
                {
                    lastException = currentException;
                    retryCounters[operationName]++;

                    LogError(operationName, currentException.Message, currentException.StackTrace, operationName);

                    if (retryCounters[operationName] < maxRetries)
                    {
                        Debug.LogWarning($"Operation '{operationName}' failed. Retrying... " +
                                       $"(Attempt {retryCounters[operationName]}/{maxRetries})");

                        yield return new WaitForSeconds(retryDelay);

                        // Try recovery actions
                        if (enableAutoRecovery)
                        {
                            yield return AttemptRecovery(operationName, currentException);
                        }
                    }
                    else
                    {
                        Debug.LogError($"Operation '{operationName}' failed after {maxRetries} attempts.");
                        Debug.LogError($"Last error: {lastException.Message}");
                        // Don't throw here as we're in an iterator
                        yield break;
                    }
                }
                else if (success)
                {
                    retryCounters[operationName] = 0; // Reset counter on success
                }
            }
        }

        /// <summary>
        /// Attempt automatic recovery based on error type
        /// </summary>
        private IEnumerator AttemptRecovery(string operationName, Exception error)
        {
            Debug.Log($"Attempting automatic recovery for '{operationName}'");

            // Memory-related recovery
            if (error is OutOfMemoryException || error.Message.Contains("memory"))
            {
                Debug.Log("Performing memory cleanup...");
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Resources.UnloadUnusedAssets();
                yield return new WaitForSeconds(2f);
            }

            // File I/O recovery
            if (error is IOException || error.Message.Contains("file") || error.Message.Contains("disk"))
            {
                Debug.Log("Waiting for file system...");
                yield return new WaitForSeconds(3f);
            }

            // Render texture recovery
            if (error.Message.Contains("RenderTexture") || error.Message.Contains("texture"))
            {
                Debug.Log("Recreating render textures...");
                // Find and reset render capture components
                var renderCapture = FindObjectOfType<Rendering.RenderCapture>();
                if (renderCapture != null)
                {
                    renderCapture.Cleanup();
                    renderCapture.Initialize(512); // Default resolution
                }
                yield return new WaitForEndOfFrame();
            }
        }

        /// <summary>
        /// Save checkpoint for resuming
        /// </summary>
        public void SaveCheckpoint(string bodyID, string groupName, string animationName,
            int directionIndex, int frameIndex)
        {
            if (!enableCheckpoints)
                return;

            lastCheckpoint = new CheckpointData
            {
                bodyID = bodyID,
                groupName = groupName,
                animationName = animationName,
                directionIndex = directionIndex,
                frameIndex = frameIndex,
                timestamp = DateTime.Now
            };

            // Save to PlayerPrefs for persistence
            PlayerPrefs.SetString("SpriteGen_LastCheckpoint", JsonUtility.ToJson(lastCheckpoint));
            PlayerPrefs.Save();

            Debug.Log($"Checkpoint saved: {lastCheckpoint.GetKey()}");
        }

        /// <summary>
        /// Load last checkpoint
        /// </summary>
        public CheckpointData LoadCheckpoint()
        {
            if (!enableCheckpoints)
                return null;

            string checkpointJson = PlayerPrefs.GetString("SpriteGen_LastCheckpoint", "");
            if (string.IsNullOrEmpty(checkpointJson))
                return null;

            try
            {
                lastCheckpoint = JsonUtility.FromJson<CheckpointData>(checkpointJson);
                Debug.Log($"Checkpoint loaded: {lastCheckpoint.GetKey()}");
                return lastCheckpoint;
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load checkpoint: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Clear checkpoint data
        /// </summary>
        public void ClearCheckpoint()
        {
            lastCheckpoint = null;
            PlayerPrefs.DeleteKey("SpriteGen_LastCheckpoint");
            PlayerPrefs.Save();
            Debug.Log("Checkpoint cleared");
        }

        /// <summary>
        /// Check if can resume from checkpoint
        /// </summary>
        public bool CanResumeFromCheckpoint()
        {
            if (!enableCheckpoints)
                return false;

            return PlayerPrefs.HasKey("SpriteGen_LastCheckpoint");
        }

        /// <summary>
        /// Log an error
        /// </summary>
        private void LogError(string type, string message, string stackTrace, string context)
        {
            ErrorLog log = new ErrorLog(type, message, stackTrace, context);
            errorLogs.Add(log);

            // Keep only last 100 errors
            if (errorLogs.Count > 100)
            {
                errorLogs.RemoveAt(0);
            }
        }

        /// <summary>
        /// Get error report
        /// </summary>
        public string GetErrorReport()
        {
            System.Text.StringBuilder report = new System.Text.StringBuilder();
            report.AppendLine("=== Error Report ===");
            report.AppendLine($"Total Errors: {errorLogs.Count}");
            report.AppendLine();

            foreach (var log in errorLogs)
            {
                report.AppendLine($"[{log.timestamp:yyyy-MM-dd HH:mm:ss}] {log.errorType}");
                report.AppendLine($"Message: {log.errorMessage}");
                report.AppendLine($"Context: {log.context}");
                report.AppendLine();
            }

            return report.ToString();
        }

        /// <summary>
        /// Save error report to file
        /// </summary>
        public void SaveErrorReport(string filePath)
        {
            string report = GetErrorReport();
            try
            {
                File.WriteAllText(filePath, report);
                Debug.Log($"Error report saved to: {filePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to save error report: {e.Message}");
            }
        }

        /// <summary>
        /// Reset retry counters
        /// </summary>
        public void ResetRetryCounters()
        {
            retryCounters.Clear();
        }

        /// <summary>
        /// Get retry count for operation
        /// </summary>
        public int GetRetryCount(string operationName)
        {
            return retryCounters.ContainsKey(operationName) ? retryCounters[operationName] : 0;
        }

        /// <summary>
        /// Handle critical error
        /// </summary>
        public void HandleCriticalError(Exception error, string context)
        {
            LogError("CRITICAL", error.Message, error.StackTrace, context);

            // Save emergency checkpoint
            if (lastCheckpoint != null)
            {
                SaveCheckpoint(
                    lastCheckpoint.bodyID,
                    lastCheckpoint.groupName,
                    lastCheckpoint.animationName,
                    lastCheckpoint.directionIndex,
                    lastCheckpoint.frameIndex
                );
            }

            // Save error report
            string reportPath = Path.Combine(Application.dataPath, $"error_report_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            SaveErrorReport(reportPath);

            Debug.LogError($"Critical error in {context}: {error.Message}\nError report saved to: {reportPath}");
        }
    }
}