using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Validations;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Linq;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Inner container for holding instructions within AP Load Model instruction.
    /// This is a minimal container that only holds instructions (no triggers or conditions UI).
    /// Exported for proper JSON deserialization but hidden from user UI (no Category metadata).
    /// </summary>
    [ExportMetadata("Name", "InstructionContainer")]
    [ExportMetadata("Description", "Internal container for AP Load Model instructions")]
    [ExportMetadata("Icon", "ContainerSVG")]
    // No Category metadata - this hides it from the sequencer UI
    [Export(typeof(ISequenceContainer))]
    [Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.OptIn)]
    public class InstructionContainer : SequentialContainer, ISequenceContainer, IValidatable
    {
        [ImportingConstructor]
        public InstructionContainer() : base()
        {
        }

        public override object Clone()
        {
            var clone = new InstructionContainer();
            clone.Items = new ObservableCollection<ISequenceItem>(Items.Select(i => i.Clone() as ISequenceItem));
            foreach (var item in clone.Items)
            {
                item.AttachNewParent(clone);
            }
            return clone;
        }

        private readonly object _lockObj = new object();

        /// <summary>
        /// Reference to the parent instruction that owns this container.
        /// Uses object type to avoid ISequenceEntity dependency issues.
        /// </summary>
        private object _pseudoParent;
        public object PseudoParent
        {
            get => _pseudoParent;
            set => _pseudoParent = value;
        }

        public override void ResetProgress()
        {
            base.ResetProgress();
        }

        public new void MoveUp(ISequenceItem item)
        {
            lock (_lockObj)
            {
                var index = Items.IndexOf(item);
                if (index == 0)
                {
                    return;
                }
                else
                {
                    base.MoveUp(item);
                }
            }
        }

        /// <summary>
        /// Keep the last item inside this container. The base implementation would try to
        /// move it into this container's parent, but the parent holds the owning instruction,
        /// not this container, so the item would land in the wrong place.
        /// </summary>
        public new void MoveDown(ISequenceItem item)
        {
            lock (_lockObj)
            {
                var index = Items.IndexOf(item);
                if (index == Items.Count - 1)
                {
                    return;
                }
                base.MoveDown(item);
            }
        }
    }
}
