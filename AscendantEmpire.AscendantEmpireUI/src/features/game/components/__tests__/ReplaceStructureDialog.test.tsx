import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { StructureDisplayInfoDto } from "@/features/map/api/structureDisplayApi";
import { structureImageSrc } from "@/features/map/util/structureImages";
import ReplaceStructureDialog from "../ReplaceStructureDialog";

const watchTower: StructureDisplayInfoDto = {
  structureId: 2,
  code: "wooden-watch-tower",
  name: "Wooden Watch Tower",
  mapImagePath: "",
  slots: ["Primary"],
};

const village: StructureDisplayInfoDto = { structureId: 1, code: "village", name: "Village", mapImagePath: "", slots: ["Primary"] };

describe("ReplaceStructureDialog", () => {
  it("shows the standing structure above the one replacing it, each with its image", () => {
    render(<ReplaceStructureDialog current={watchTower} proposed={village} onConfirm={vi.fn()} onCancel={vi.fn()} />);

    expect(document.body).toHaveTextContent(/Do you want to replace\s*Wooden Watch Tower\s*with\s*Village/);

    const imageSources = [...document.body.querySelectorAll("img")].map((image) => image.getAttribute("src"));

    expect(imageSources).toEqual([structureImageSrc("wooden-watch-tower"), structureImageSrc("village")]);
  });

  it("confirms from Replace and backs out from Cancel", async () => {
    const onConfirm = vi.fn();
    const onCancel = vi.fn();

    render(<ReplaceStructureDialog current={watchTower} proposed={village} onConfirm={onConfirm} onCancel={onCancel} />);

    await userEvent.click(screen.getByRole("button", { name: "Cancel" }));

    expect(onCancel).toHaveBeenCalledOnce();
    expect(onConfirm).not.toHaveBeenCalled();

    await userEvent.click(screen.getByRole("button", { name: "Replace" }));

    expect(onConfirm).toHaveBeenCalledOnce();
  });

  it("stays closed while there is nothing to ask about", () => {
    render(<ReplaceStructureDialog current={null} proposed={null} onConfirm={vi.fn()} onCancel={vi.fn()} />);

    expect(screen.queryByRole("button", { name: "Replace" })).not.toBeInTheDocument();
  });
});
