import { useId, useRef, type KeyboardEvent, type ReactNode } from "react";

export interface TabGroupTab<TKey extends string> {
  key: TKey;
  label: string;
  content: ReactNode;
}

export type TabGroupOrientation = "horizontal" | "vertical";

export interface TabGroupProps<TKey extends string> {
  /** Names the group for screen readers. */
  label: string;
  tabs: TabGroupTab<TKey>[];
  activeTab: TKey;
  onTabChange: (key: TKey) => void;
  /** Vertical tabs run down the left edge, fill the height they are given and scroll their content. */
  orientation?: TabGroupOrientation;
}

const ORIENTATION_STYLES = {
  horizontal: {
    previousKey: "ArrowLeft",
    nextKey: "ArrowRight",
    group: undefined,
    tabList: "mb-3 flex border-b border-slate-200",
    tab: "-mb-px border-b-2 px-3 py-2",
    activeTab: "border-[var(--bs-primary)] text-slate-900",
    inactiveTab: "border-transparent text-slate-600 hover:text-slate-900",
    panel: undefined,
  },
  vertical: {
    previousKey: "ArrowUp",
    nextKey: "ArrowDown",
    group: "flex h-full",
    tabList: "flex shrink-0 flex-col gap-1 border-r border-slate-300 bg-slate-100 pl-1 pt-2",
    // Each tab overlaps the list's border, so the active one can cover it and join onto its content.
    tab: "-mr-px rounded-l-md border border-l-4 px-1 py-1 [writing-mode:vertical-rl]",
    activeTab: "border-slate-300 border-l-[var(--bs-primary)] border-r-white bg-white text-slate-900",
    inactiveTab: "border-slate-300 bg-slate-200 text-slate-600 hover:bg-slate-50 hover:text-slate-900",
    panel: "min-w-0 flex-1 overflow-y-auto",
  },
};

/** A row of tabs beside the active tab's content. Only that content is mounted. */
export default function TabGroup<TKey extends string>({ label, tabs, activeTab, onTabChange, orientation = "horizontal" }: TabGroupProps<TKey>) {
  const id = useId();
  const tabListRef = useRef<HTMLDivElement>(null);
  const styles = ORIENTATION_STYLES[orientation];

  const handleKeyDown = (event: KeyboardEvent) => {
    const step = event.key === styles.nextKey ? 1 : event.key === styles.previousKey ? -1 : 0;

    if (step === 0) {
      return;
    }

    event.preventDefault();
    const activeIndex = tabs.findIndex((tab) => tab.key === activeTab);
    const nextIndex = (activeIndex + step + tabs.length) % tabs.length;
    onTabChange(tabs[nextIndex].key);
    tabListRef.current?.querySelectorAll<HTMLButtonElement>('[role="tab"]')[nextIndex].focus();
  };

  return (
    <div className={styles.group}>
      <div ref={tabListRef} role="tablist" aria-label={label} aria-orientation={orientation} className={styles.tabList} onKeyDown={handleKeyDown}>
        {tabs.map((tab) => {
          const isActive = tab.key === activeTab;

          return (
            <button
              key={tab.key}
              type="button"
              role="tab"
              id={`${id}-${tab.key}-tab`}
              aria-selected={isActive}
              aria-controls={isActive ? `${id}-${tab.key}-panel` : undefined}
              tabIndex={isActive ? 0 : -1}
              onClick={() => onTabChange(tab.key)}
              className={`${styles.tab} text-sm font-medium ${isActive ? styles.activeTab : styles.inactiveTab}`}>
              {tab.label}
            </button>
          );
        })}
      </div>
      <div role="tabpanel" id={`${id}-${activeTab}-panel`} aria-labelledby={`${id}-${activeTab}-tab`} className={styles.panel}>
        {tabs.find((tab) => tab.key === activeTab)?.content}
      </div>
    </div>
  );
}
