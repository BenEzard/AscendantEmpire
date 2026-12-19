import { useId, useRef, type KeyboardEvent, type ReactNode } from "react";

export interface TabGroupTab<TKey extends string> {
  key: TKey;
  label: string;
  content: ReactNode;
}

export interface TabGroupProps<TKey extends string> {
  /** Names the group for screen readers. */
  label: string;
  tabs: TabGroupTab<TKey>[];
  activeTab: TKey;
  onTabChange: (key: TKey) => void;
}

/** A horizontal row of tabs above the active tab's content. Only that content is mounted. */
export default function TabGroup<TKey extends string>({ label, tabs, activeTab, onTabChange }: TabGroupProps<TKey>) {
  const id = useId();
  const tabListRef = useRef<HTMLDivElement>(null);

  const handleKeyDown = (event: KeyboardEvent) => {
    const step = event.key === "ArrowRight" ? 1 : event.key === "ArrowLeft" ? -1 : 0;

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
    <div>
      <div ref={tabListRef} role="tablist" aria-label={label} className="mb-3 flex border-b border-slate-200" onKeyDown={handleKeyDown}>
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
              className={`-mb-px border-b-2 px-3 py-2 text-sm font-medium ${
                isActive ? "border-[var(--bs-primary)] text-slate-900" : "border-transparent text-slate-600 hover:text-slate-900"
              }`}>
              {tab.label}
            </button>
          );
        })}
      </div>
      <div role="tabpanel" id={`${id}-${activeTab}-panel`} aria-labelledby={`${id}-${activeTab}-tab`}>
        {tabs.find((tab) => tab.key === activeTab)?.content}
      </div>
    </div>
  );
}
