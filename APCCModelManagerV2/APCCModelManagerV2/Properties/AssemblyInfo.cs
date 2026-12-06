using System.Reflection;
using System.Runtime.InteropServices;

// General Information about an assembly is controlled through the following
// set of attributes. Change these attribute values to modify the information
// associated with an assembly.
[assembly: AssemblyTitle("AP Model Manager")]
[assembly: AssemblyDescription("Manage Astro-Physics pointing models in NINA sequences")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("Brian Valente")]
[assembly: AssemblyProduct("APCCModelManagerV2")]
[assembly: AssemblyCopyright("Copyright © 2024-2026 Brian Valente")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]

// Setting ComVisible to false makes the types in this assembly not visible
// to COM components.  If you need to access a type in this assembly from
// COM, set the ComVisible attribute to true on that type.
[assembly: ComVisible(false)]

// The following GUID is for the ID of the typelib if this project is exposed to COM
[assembly: Guid("d4e3a1c5-8f2e-4b6a-9c7d-1e5f8a9b2c3d")]

// Version information for an assembly consists of the following four values:
//
//      Major Version
//      Minor Version
//      Build Number
//      Revision
//
// You can specify all the values or you can default the Build and Revision Numbers
// by using the '*' as shown below:
// [assembly: AssemblyVersion("1.0.*")]
[assembly: AssemblyVersion("2.0.0.27")]
[assembly: AssemblyFileVersion("2.0.0.27")]

// Minimum NINA version
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.0.0.9001")]

// Short description for the plugin manager
[assembly: AssemblyMetadata("ShortDescription", "Manage Astro-Physics pointing models with automatic model selection based on target position")]

// Long description
[assembly: AssemblyMetadata("LongDescription", @"This plugin provides advanced sequencer instructions to manage Astro-Physics pointing models (.pnt files) through APCC. 

Features:
- Manual model selection with file browser
- Automatic model selection based on target declination and hour angle
- Model database with expiration tracking
- Configurable model storage location
- Integration with APCC via ASCOM commands

The plugin analyzes your target's position and automatically selects the most appropriate pointing model, or creates a new one if needed.")]

// License
[assembly: AssemblyMetadata("License", "MPL-2.0")]
[assembly: AssemblyMetadata("LicenseURL", "https://www.mozilla.org/en-US/MPL/2.0/")]

// Repository
[assembly: AssemblyMetadata("Repository", "https://github.com/bvalente22/APCCModelManagerV2")]

// Homepage
[assembly: AssemblyMetadata("Homepage", "https://github.com/bvalente22/APCCModelManagerV2")]

// Tags for searching
[assembly: AssemblyMetadata("Tags", "astro-physics,apcc,pointing,model,mount")]
