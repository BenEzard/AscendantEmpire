import { render } from "@testing-library/react";

import InformationalItem from "../components/items/InformationalItem";
import type { NotificationItem } from "../types";

const ITEM: NotificationItem = { id: "info:0", label: "First contact: Rome have introduced themselves.", isHandled: false };

describe("InformationalItem", () => {
  it("draws the picture when the item has one", () => {
    const { container } = render(<InformationalItem item={{ ...ITEM, iconSrc: "/portraits/rome.png" }} onClickItem={() => {}} />);

    expect(container.querySelector("img")).toHaveAttribute("src", "/portraits/rome.png");
  });

  it("draws the line alone when the item has no picture", () => {
    const { container } = render(<InformationalItem item={ITEM} onClickItem={() => {}} />);

    expect(container.querySelector("img")).toBeNull();
  });
});
