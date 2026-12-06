using System.ComponentModel.Composition;
using System.Windows;

namespace APCCModelManagerV2.SequenceItems
{
    // The buttons bind to commands on LoadAPModelInstructionBase; no code-behind needed.
    [Export(typeof(ResourceDictionary))]
    public partial class LoadAPModelSimpleInstructionView : ResourceDictionary
    {
        public LoadAPModelSimpleInstructionView()
        {
            InitializeComponent();
        }
    }
}
