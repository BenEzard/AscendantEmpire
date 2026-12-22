import { useRef, useState } from "react";

import { Button, PagedDialog } from "@/components/ui";
import EdictsPage, { type EdictsPageHandle } from "./EdictsPage";

interface DomesticAdvisorDialogProps {
  show: boolean;
  onClose: () => void;
}

/**
 * Domestic Advisor dialog.
 *
 * <remarks>
 * <para>
 * Opened from the Advisors group of the game toolbar. Carries the Edicts page, the player's standing empire-wide orders, rations among them. Save lives in
 * the footer, as on the Military Advisor. The section carries no icon, so its label shows on the tab, which is why the nav column is sized to its content.
 * </para>
 * </remarks>
 */
export default function DomesticAdvisorDialog({ show, onClose }: DomesticAdvisorDialogProps) {
  const edictsRef = useRef<EdictsPageHandle>(null);
  const [isSaving, setIsSaving] = useState(false);

  async function handleSave() {
    setIsSaving(true);
    try {
      await edictsRef.current?.save();
    } finally {
      setIsSaving(false);
    }
  }

  return (
    <PagedDialog
      open={show}
      title="Domestic Advisor"
      size="lg"
      height={340}
      sidebarWidth="content"
      panelClassName="thick-border-modal"
      onCancel={onClose}
      onCommit={handleSave}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Close
          </Button>
          <Button variant="success" disabled={isSaving} onClick={handleSave}>
            {isSaving ? "Saving…" : "Save"}
          </Button>
        </>
      }
      sections={[
        {
          key: "edicts",
          label: "Edicts",
          // Mounted only while shown, so reopening reads the edicts afresh.
          content: show ? <EdictsPage ref={edictsRef} /> : null,
        },
      ]}
    />
  );
}
