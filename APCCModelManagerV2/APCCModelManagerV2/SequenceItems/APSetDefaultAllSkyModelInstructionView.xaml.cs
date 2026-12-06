using System.ComponentModel.Composition;
using System.Windows;

namespace APCCModelManagerV2.SequenceItems
{
    // The buttons bind to commands on the instruction; no code-behind needed.
    [Export(typeof(ResourceDictionary))]
    public partial class APSetDefaultAllSkyModelInstructionView : ResourceDictionary
    {
        public APSetDefaultAllSkyModelInstructionView()
        {
            InitializeComponent();
        }
    }
}
