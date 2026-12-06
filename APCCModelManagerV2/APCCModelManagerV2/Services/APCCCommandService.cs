using System;
using System.Threading;
using System.Threading.Tasks;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Core.Utility;

namespace APCCModelManagerV2.Services
{
    /// <summary>
    /// Service for communicating with APCC through ASCOM CommandString
    /// </summary>
    public class APCCCommandService
    {
        private readonly ITelescopeMediator _telescopeMediator;

        public APCCCommandService(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
        }

        /// <summary>
        /// Gets the currently loaded pointing model path from APCC
        /// </summary>
        /// <returns>Full path to the currently active model file, or null if failed</returns>
        public async Task<string> GetCurrentModelPathAsync(CancellationToken ct)
        {
            try
            {
                var telescopeInfo = _telescopeMediator.GetInfo();
                
                if (!telescopeInfo.Connected)
                {
                    Logger.Warning("APCCCommandService: Cannot get current model - Telescope not connected");
                    return null;
                }

                Logger.Info("═══════════════════════════════════════════════════════");
                Logger.Info("APCCCommandService: GET CURRENT MODEL");
                Logger.Info($"  Mount: {telescopeInfo.Name}");
                Logger.Info($"  Driver: {telescopeInfo.DriverInfo}");
                Logger.Info("  Sending command: ZZ03");
                
                string command = "ZZ03";
                
                string response = await Task.Run(() => 
                {
                    try
                    {
                        Logger.Info($"  Calling TelescopeMediator.SendCommandString(\"{command}\")...");
                        var result = _telescopeMediator.SendCommandString(command);
                        return result;
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"  Exception in SendCommandString: {ex.Message}");
                        throw;
                    }
                }, ct);

                Logger.Info($"  Response received: [{response ?? "NULL"}]");
                Logger.Info($"  Response length: {response?.Length ?? 0} characters");

                if (string.IsNullOrWhiteSpace(response))
                {
                    Logger.Warning("  APCC returned empty/null response");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return null;
                }

                string trimmedResponse = response.Trim();
                Logger.Info($"  Trimmed response: [{trimmedResponse}]");
                Logger.Info($"  SUCCESS: Retrieved current model path");
                Logger.Info("═══════════════════════════════════════════════════════");
                
                return trimmedResponse;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Error("═══════════════════════════════════════════════════════");
                Logger.Error($"APCCCommandService: Error getting current model");
                Logger.Error($"  Exception: {ex.GetType().Name}");
                Logger.Error($"  Message: {ex.Message}");
                Logger.Error($"  Stack: {ex.StackTrace}");
                Logger.Error("═══════════════════════════════════════════════════════");
                return null;
            }
        }

        /// <summary>
        /// Loads a pointing model in APCC
        /// </summary>
        /// <param name="modelFilePath">Full path to the .pnt model file</param>
        /// <param name="debugMode">If true, show message boxes for status</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>True if successful, false otherwise</returns>
        public async Task<(bool success, string message)> LoadModelAsync(string modelFilePath, bool debugMode, CancellationToken ct)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(modelFilePath))
                {
                    Logger.Warning("APCCCommandService: Model file path is empty");
                    return (false, "Model file path is empty");
                }

                var telescopeInfo = _telescopeMediator.GetInfo();
                
                if (!telescopeInfo.Connected)
                {
                    Logger.Warning("APCCCommandService: Telescope not connected");
                    return (false, "Telescope not connected. Please connect your mount in NINA.");
                }

                if (!System.IO.File.Exists(modelFilePath))
                {
                    Logger.Warning($"APCCCommandService: Model file not found: {modelFilePath}");
                    return (false, $"Model file not found: {modelFilePath}");
                }

                Logger.Info("═══════════════════════════════════════════════════════");
                Logger.Info("APCCCommandService: LOAD POINTING MODEL");
                Logger.Info($"  Mount: {telescopeInfo.Name}");
                Logger.Info($"  Driver: {telescopeInfo.DriverInfo}");
                Logger.Info($"  Model file: {modelFilePath}");
                Logger.Info($"  File exists: {System.IO.File.Exists(modelFilePath)}");
                Logger.Info($"  Debug mode: {debugMode}");
                
                string command = $"ZZ03,{modelFilePath}";
                Logger.Info($"  Sending command: {command}");
                
                string response = await Task.Run(() => 
                {
                    try
                    {
                        Logger.Info($"  Calling TelescopeMediator.SendCommandString...");
                        var result = _telescopeMediator.SendCommandString(command);
                        return result;
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"  Exception in SendCommandString: {ex.Message}");
                        throw;
                    }
                }, ct);

                Logger.Info($"  Response received: [{response ?? "NULL"}]");
                Logger.Info($"  Response length: {response?.Length ?? 0} characters");

                if (string.IsNullOrWhiteSpace(response))
                {
                    Logger.Warning("  APCC returned empty/null response");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return (false, "APCC returned empty response");
                }

                string trimmedResponse = response.Trim();
                Logger.Info($"  Trimmed response: [{trimmedResponse}]");

                // Check if response is "1" for success
                // Per ASCOM spec: "1" = success, all other values = error
                if (trimmedResponse == "1")
                {
                    Logger.Info($"  SUCCESS: Model loaded successfully");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    
                    // Show message box if debug mode is enabled
                    if (debugMode)
                    {
                        System.Windows.MessageBox.Show(
                            $"Model loaded successfully:\n\n{System.IO.Path.GetFileName(modelFilePath)}", 
                            "AP Load Model", 
                            System.Windows.MessageBoxButton.OK, 
                            System.Windows.MessageBoxImage.Information);
                    }
                    
                    return (true, "Model loaded successfully");
                }
                else
                {
                    // Detailed error handling based on response
                    string errorMessage = GetLoadModelErrorMessage(trimmedResponse, modelFilePath);
                    
                    Logger.Warning($"  FAILED: {errorMessage}");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return (false, errorMessage);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Error("═══════════════════════════════════════════════════════");
                Logger.Error($"APCCCommandService: Error loading model");
                Logger.Error($"  Exception: {ex.GetType().Name}");
                Logger.Error($"  Message: {ex.Message}");
                Logger.Error($"  Stack: {ex.StackTrace}");
                Logger.Error("═══════════════════════════════════════════════════════");
                return (false, $"Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Sets pointing correction state
        /// </summary>
        /// <param name="enable">True to enable, false to disable</param>
        /// <param name="debugMode">If true, show message boxes for status</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>True if successful, false otherwise</returns>
        public async Task<(bool success, string message)> SetPointingCorrectionAsync(bool enable, bool debugMode, CancellationToken ct)
        {
            return await ExecuteModelOptionCommand("ZZ01", enable ? 1 : 0, "Pointing Correction", debugMode, ct);
        }

        /// <summary>
        /// Sets tracking rate correction state
        /// </summary>
        /// <param name="enable">True to enable, false to disable</param>
        /// <param name="debugMode">If true, show message boxes for status</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>True if successful, false otherwise</returns>
        public async Task<(bool success, string message)> SetTrackingRateCorrectionAsync(bool enable, bool debugMode, CancellationToken ct)
        {
            return await ExecuteModelOptionCommand("ZZ02", enable ? 1 : 0, "Tracking Rate Correction", debugMode, ct);
        }

        /// <summary>
        /// Sets Dec Arc tracking state
        /// </summary>
        /// <param name="enable">True to enable, false to disable</param>
        /// <param name="debugMode">If true, show message boxes for status</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>True if successful, false otherwise</returns>
        public async Task<(bool success, string message)> SetDecArcTrackingAsync(bool enable, bool debugMode, CancellationToken ct)
        {
            return await ExecuteModelOptionCommand("ZZDA", enable ? 1 : 0, "Dec Arc Tracking", debugMode, ct);
        }

        /// <summary>
        /// Sets Horizon Limits enabled/disabled state
        /// </summary>
        /// <param name="enable">True to enable, false to disable</param>
        /// <param name="debugMode">If true, show message boxes for status</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>True if successful, false otherwise</returns>
        public async Task<(bool success, string message)> SetHorizonLimitsAsync(bool enable, bool debugMode, CancellationToken ct)
        {
            return await ExecuteModelOptionCommand("*HORIZONLIMITS", enable ? 1 : 0, "Horizon Limits", debugMode, ct);
        }

        /// <summary>
        /// Gets the current Horizon Limits status from APCC
        /// </summary>
        /// <param name="ct">Cancellation token</param>
        /// <returns>True if enabled, false if disabled, null if could not determine</returns>
        public async Task<bool?> GetHorizonLimitsStatusAsync(CancellationToken ct)
        {
            try
            {
                var telescopeInfo = _telescopeMediator.GetInfo();
                
                if (!telescopeInfo.Connected)
                {
                    Logger.Warning("APCCCommandService: Cannot get horizon limits status - Telescope not connected");
                    return null;
                }

                Logger.Info("═══════════════════════════════════════════════════════");
                Logger.Info("APCCCommandService: GET HORIZON LIMITS STATUS");
                Logger.Info($"  Mount: {telescopeInfo.Name}");
                Logger.Info("  Sending command: *HORIZONLIMITS");
                
                string command = "*HORIZONLIMITS";
                
                string response = await Task.Run(() => 
                {
                    try
                    {
                        Logger.Info($"  Calling TelescopeMediator.SendCommandString(\"{command}\")...");
                        var result = _telescopeMediator.SendCommandString(command);
                        return result;
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"  Exception in SendCommandString: {ex.Message}");
                        throw;
                    }
                }, ct);

                Logger.Info($"  Response received: [{response ?? "NULL"}]");

                if (string.IsNullOrWhiteSpace(response))
                {
                    Logger.Warning("  APCC returned empty/null response");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return null;
                }

                string trimmedResponse = response.Trim();
                Logger.Info($"  Trimmed response: [{trimmedResponse}]");

                // Parse result - the response is comma-separated with status as second value
                // e.g., "value,1" where 1=enabled, 0=disabled
                var parts = trimmedResponse.Split(',');
                if (parts.Length >= 2)
                {
                    bool isEnabled = parts[1].Trim() == "1";
                    Logger.Info($"  Horizon limits status: {(isEnabled ? "ENABLED" : "DISABLED")}");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return isEnabled;
                }
                else if (trimmedResponse == "1" || trimmedResponse == "0")
                {
                    // Simple response format
                    bool isEnabled = trimmedResponse == "1";
                    Logger.Info($"  Horizon limits status: {(isEnabled ? "ENABLED" : "DISABLED")}");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return isEnabled;
                }

                Logger.Warning($"  Could not parse response: {trimmedResponse}");
                Logger.Info("═══════════════════════════════════════════════════════");
                return null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Error("═══════════════════════════════════════════════════════");
                Logger.Error($"APCCCommandService: Error getting horizon limits status");
                Logger.Error($"  Exception: {ex.GetType().Name}");
                Logger.Error($"  Message: {ex.Message}");
                Logger.Error($"  Stack: {ex.StackTrace}");
                Logger.Error("═══════════════════════════════════════════════════════");
                return null;
            }
        }

        /// <summary>
        /// Helper method to execute model option commands
        /// </summary>
        private async Task<(bool success, string message)> ExecuteModelOptionCommand(string baseCommand, int value, string optionName, bool debugMode, CancellationToken ct)
        {
            try
            {
                var telescopeInfo = _telescopeMediator.GetInfo();
                
                if (!telescopeInfo.Connected)
                {
                    Logger.Warning($"APCCCommandService: Cannot set {optionName} - Telescope not connected");
                    return (false, "Telescope not connected");
                }

                Logger.Info("═══════════════════════════════════════════════════════");
                Logger.Info($"APCCCommandService: SET {optionName.ToUpper()}");
                Logger.Info($"  Mount: {telescopeInfo.Name}");
                Logger.Info($"  Option: {optionName}");
                Logger.Info($"  Value: {value} ({(value == 1 ? "Enabled" : "Disabled")})");
                Logger.Info($"  Debug mode: {debugMode}");
                
                string command = $"{baseCommand},{value}";
                Logger.Info($"  Sending command: {command}");
                
                string response = await Task.Run(() => 
                {
                    try
                    {
                        Logger.Info($"  Calling TelescopeMediator.SendCommandString...");
                        var result = _telescopeMediator.SendCommandString(command);
                        return result;
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"  Exception in SendCommandString: {ex.Message}");
                        throw;
                    }
                }, ct);

                Logger.Info($"  Response received: [{response ?? "NULL"}]");

                if (string.IsNullOrWhiteSpace(response))
                {
                    Logger.Warning($"  APCC returned empty/null response");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return (false, "APCC returned empty response");
                }

                string trimmedResponse = response.Trim();
                Logger.Info($"  Trimmed response: [{trimmedResponse}]");

                // Check if response indicates success
                // Standard commands return "1" for success
                // Horizon limits returns "1,X" where first digit is success (1) and second is state (0/1)
                bool isSuccess = trimmedResponse == "1" || trimmedResponse.StartsWith("1,");
                
                if (isSuccess)
                {
                    Logger.Info($"  SUCCESS: {optionName} {(value == 1 ? "enabled" : "disabled")}");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    
                    // Show message box if debug mode is enabled
                    if (debugMode)
                    {
                        System.Windows.MessageBox.Show(
                            $"{optionName} {(value == 1 ? "enabled" : "disabled")} successfully", 
                            "AP Set Model Options", 
                            System.Windows.MessageBoxButton.OK, 
                            System.Windows.MessageBoxImage.Information);
                    }
                    
                    return (true, $"{optionName} {(value == 1 ? "enabled" : "disabled")}");
                }
                else
                {
                    // Detailed error handling based on response
                    string errorMessage = GetModelOptionErrorMessage(trimmedResponse, optionName, baseCommand, value);
                    
                    Logger.Warning($"  FAILED: {errorMessage}");
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return (false, errorMessage);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Error("═══════════════════════════════════════════════════════");
                Logger.Error($"APCCCommandService: Error setting {optionName}");
                Logger.Error($"  Exception: {ex.GetType().Name}");
                Logger.Error($"  Message: {ex.Message}");
                Logger.Error($"  Stack: {ex.StackTrace}");
                Logger.Error("═══════════════════════════════════════════════════════");
                return (false, $"Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Verifies that the telescope is connected and is an AP mount with APCC
        /// </summary>
        /// <returns>True if compatible, false otherwise</returns>
        public bool VerifyAPCCCompatibility()
        {
            try
            {
                var telescopeInfo = _telescopeMediator.GetInfo();
                
                if (!telescopeInfo.Connected)
                {
                    Logger.Info("APCCCommandService: Telescope not connected");
                    return false;
                }

                string driverName = telescopeInfo.DriverInfo?.ToLower() ?? "";
                
                // Check if it's an Astro-Physics driver
                bool isAPDriver = driverName.Contains("astro-physics") || 
                                  driverName.Contains("astrophysics") ||
                                  driverName.Contains("ap v2");

                if (!isAPDriver)
                {
                    Logger.Warning($"APCCCommandService: Connected telescope does not appear to be an AP mount: {telescopeInfo.DriverInfo}");
                }
                else
                {
                    Logger.Info($"APCCCommandService: AP mount detected: {telescopeInfo.DriverInfo}");
                }

                return isAPDriver;
            }
            catch (Exception ex)
            {
                Logger.Error($"APCCCommandService: Error verifying APCC compatibility: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Generate detailed error message for model loading failures
        /// </summary>
        private string GetLoadModelErrorMessage(string response, string modelFilePath)
        {
            // Per ASCOM spec: "1" = success, anything else is an error
            // Common error scenarios:
            // "0" = Generic failure
            // Empty/null = Communication failure
            // Other values = APCC-specific error codes
            
            if (string.IsNullOrWhiteSpace(response))
            {
                return "APCC returned empty response. Check APCC connection.";
            }
            
            switch (response)
            {
                case "0":
                    return $"Failed to load model. APCC rejected the command. Verify the model file is valid and APCC is running.";
                
                default:
                    // Unknown error code from APCC
                    return $"APCC returned error code: {response}. Expected '1' for success. Check APCC logs for details.";
            }
        }

        /// <summary>
        /// Generate detailed error message for model option command failures
        /// </summary>
        private string GetModelOptionErrorMessage(string response, string optionName, string command, int value)
        {
            // Per ASCOM spec: "1" = success, anything else is an error
            
            if (string.IsNullOrWhiteSpace(response))
            {
                return "APCC returned empty response. Check APCC connection.";
            }
            
            string action = value == 1 ? "enable" : "disable";
            
            switch (response)
            {
                case "0":
                    // Special case for Dec Arc - might require license
                    if (command == "ZZDA")
                    {
                        return $"Failed to {action} {optionName}. This feature may require an APCC license or may not be supported by your mount.";
                    }
                    return $"Failed to {action} {optionName}. APCC rejected the command.";
                
                default:
                    // Unknown error code from APCC
                    return $"Failed to {action} {optionName}. APCC returned error code: {response}. Expected '1' for success.";
            }
        }
    }
}
