using UnityEngine;

namespace Decel
{
    public class SelectionPreview : MonoBehaviour
    {
        public static SelectionPreview Instance { get; private set; }
        [SerializeField] private GameObject shipHierarchy;
        [SerializeField] private GameObject[] shipPreviews;
        [SerializeField] private Vector3 rotation;

        private void Start()
        {
            Instance = this;
            CreateShipHierarchy();
        }

        private void Update()
        {
            shipHierarchy.transform.Rotate(rotation * Time.deltaTime);
        }

        private void CreateShipHierarchy()
        {
            var selectionData = SelectionManager.Instance.selectionData;
            shipPreviews = new GameObject[selectionData.Length];

            for (int i = 0; i < selectionData.Length; i++)
            {
                var shipParent = new GameObject();
                shipParent.transform.parent = shipHierarchy.transform;
                shipParent.transform.SetPositionAndRotation(shipHierarchy.transform.position, Quaternion.Euler(new Vector3(-90, 0, 0)));
                shipParent.name = selectionData[i].name;
                shipParent.SetActive(false);
                shipPreviews[i] = shipParent;

                for (int j = 0; j < selectionData[i].skins.Length; j++)
                {
                    var shipObject = Instantiate
                    (
                        selectionData[i].skins[j].skinVisual,
                        shipPreviews[i].transform.position,
                        shipPreviews[i].transform.rotation
                    );

                    shipObject.transform.parent = shipPreviews[i].transform;
                    shipObject.SetActive(false);
                }
            }
        }

        public void UpdatePreview(SelectionManager.SelectedData selectedData)
        {
            var selectionData = SelectionManager.Instance.selectionData;

            for (int i = 0; i < shipPreviews.Length; i++)
            {
                if (selectedData.vessel == i)
                {
                    shipPreviews[i].SetActive(true);

                    for (int j = 0; j < shipPreviews[i].transform.childCount; j++)
                    {
                        if (selectedData.skin == j)
                        {
                            shipPreviews[i].transform.GetChild(j).gameObject.SetActive(true);

                            var meshRenderers = shipPreviews[i].transform.GetChild(j).GetComponentsInChildren<MeshRenderer>();
                            for (int k = 0; k < meshRenderers.Length; k++)
                            {
                                meshRenderers[k].material = selectionData[selectedData.vessel].skins[selectedData.skin].skinMaterial;
                                selectionData[selectedData.vessel].skins[selectedData.skin].skinMaterial.color = selectionData[selectedData.vessel].colors[selectedData.color].primaryColor;
                            }
                            continue;
                        }

                        shipPreviews[i].transform.GetChild(j).gameObject.SetActive(false);
                    }
                    continue;
                }
                shipPreviews[i].SetActive(false);
            }

        }
    }
}