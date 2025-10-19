using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sentinel.UI.Components
{
    /// <summary>
    /// Lista virtualizada para renderizar grandes datasets con O(1) performance.
    ///
    /// Técnica: Viewport Virtualization
    /// - Solo renderiza items visibles en el viewport
    /// - Reutiliza GameObjects al hacer scroll (pooling)
    /// - Soporta listas de 10,000+ items sin lag
    ///
    /// Complejidad:
    /// - Render: O(visibleItems) ~= O(1) (típicamente 10-20 items)
    /// - Scroll: O(1) (solo actualiza items que cambiaron)
    /// - Memory: O(visibleItems) vs O(totalItems) naive
    ///
    /// Uso:
    ///   virtualList.SetItemHeight(80f);
    ///   virtualList.SetData(alertsList, (item, go) => {
    ///       var alert = item as AlertModel;
    ///       go.GetComponentInChildren<Text>().text = alert.Description;
    ///   });
    ///
    /// Ejemplo: 10,000 alertas @ 80px/item = 800,000px total
    ///   Sin virtualization: 10,000 GameObjects
    ///   Con virtualization: ~15 GameObjects (solo visibles)
    /// </summary>
    /// <typeparam name="T">Tipo de datos de la lista</typeparam>
    public class VirtualList<T> : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Altura de cada item (píxeles)")]
        public float itemHeight = 80f;

        [Tooltip("Espaciado entre items")]
        public float spacing = 4f;

        [Tooltip("Items extra a renderizar fuera del viewport (evita pop-in)")]
        public int overscan = 2;

        // UI References
        private ScrollRect _scrollRect;
        private RectTransform _contentRect;
        private RectTransform _viewportRect;

        // Data
        private List<T> _data;
        private Action<T, GameObject> _renderCallback;

        // Pooling
        private List<GameObject> _activeItems;
        private Stack<GameObject> _pooledItems;
        private GameObject _itemPrefab;

        // Scrolling state
        private int _firstVisibleIndex = -1;
        private int _lastVisibleIndex = -1;

        /// <summary>
        /// Inicializa la lista virtual.
        /// </summary>
        public void Initialize(GameObject itemPrefab)
        {
            _itemPrefab = itemPrefab;
            _data = new List<T>();
            _activeItems = new List<GameObject>();
            _pooledItems = new Stack<GameObject>();

            SetupScrollRect();
        }

        /// <summary>
        /// Configura el ScrollRect.
        /// </summary>
        private void SetupScrollRect()
        {
            // Crear ScrollRect si no existe
            if (_scrollRect == null)
            {
                var scrollGO = gameObject;
                _scrollRect = scrollGO.GetComponent<ScrollRect>();

                if (_scrollRect == null)
                {
                    _scrollRect = scrollGO.AddComponent<ScrollRect>();
                }

                // Viewport
                var viewportGO = new GameObject("Viewport");
                viewportGO.transform.SetParent(scrollGO.transform, false);
                _viewportRect = viewportGO.AddComponent<RectTransform>();
                _viewportRect.anchorMin = Vector2.zero;
                _viewportRect.anchorMax = Vector2.one;
                _viewportRect.sizeDelta = Vector2.zero;

                var mask = viewportGO.AddComponent<Mask>();
                mask.showMaskGraphic = false;

                var maskImage = viewportGO.AddComponent<Image>();
                maskImage.color = new Color(0, 0, 0, 0.01f); // Casi transparente

                // Content
                var contentGO = new GameObject("Content");
                contentGO.transform.SetParent(_viewportRect, false);
                _contentRect = contentGO.AddComponent<RectTransform>();
                _contentRect.anchorMin = new Vector2(0, 1);
                _contentRect.anchorMax = new Vector2(1, 1);
                _contentRect.pivot = new Vector2(0.5f, 1);

                // Configurar ScrollRect
                _scrollRect.viewport = _viewportRect;
                _scrollRect.content = _contentRect;
                _scrollRect.horizontal = false;
                _scrollRect.vertical = true;
                _scrollRect.scrollSensitivity = itemHeight;

                // Listener de scroll
                _scrollRect.onValueChanged.AddListener(OnScroll);
            }
        }

        /// <summary>
        /// Establece los datos y el callback de renderizado.
        /// </summary>
        public void SetData(List<T> data, Action<T, GameObject> renderCallback)
        {
            _data = data ?? new List<T>();
            _renderCallback = renderCallback;

            // Ajustar altura del content
            float totalHeight = (_data.Count * (itemHeight + spacing)) - spacing;
            _contentRect.sizeDelta = new Vector2(_contentRect.sizeDelta.x, totalHeight);

            // Reset scroll
            _scrollRect.verticalNormalizedPosition = 1f;

            // Renderizar items visibles
            UpdateVisibleItems(true);
        }

        /// <summary>
        /// Callback cuando el usuario hace scroll.
        /// </summary>
        private void OnScroll(Vector2 pos)
        {
            UpdateVisibleItems(false);
        }

        /// <summary>
        /// Actualiza los items visibles según la posición del scroll.
        /// </summary>
        private void UpdateVisibleItems(bool forceUpdate)
        {
            if (_data == null || _data.Count == 0 || _viewportRect == null)
            {
                ClearAllItems();
                return;
            }

            // Calcular rango visible
            float viewportHeight = _viewportRect.rect.height;
            float scrollOffset = _contentRect.anchoredPosition.y; // Positivo hacia abajo

            int firstIndex = Mathf.Max(0, Mathf.FloorToInt(scrollOffset / (itemHeight + spacing)) - overscan);
            int lastIndex = Mathf.Min(_data.Count - 1,
                Mathf.CeilToInt((scrollOffset + viewportHeight) / (itemHeight + spacing)) + overscan);

            // Si no cambió, no hacer nada (optimization)
            if (!forceUpdate && firstIndex == _firstVisibleIndex && lastIndex == _lastVisibleIndex)
            {
                return;
            }

            _firstVisibleIndex = firstIndex;
            _lastVisibleIndex = lastIndex;

            // Ocultar items fuera del rango
            for (int i = _activeItems.Count - 1; i >= 0; i--)
            {
                var item = _activeItems[i];
                int index = GetItemIndex(item);

                if (index < firstIndex || index > lastIndex)
                {
                    ReturnToPool(item);
                    _activeItems.RemoveAt(i);
                }
            }

            // Renderizar items en el rango
            for (int i = firstIndex; i <= lastIndex; i++)
            {
                if (!IsItemActive(i))
                {
                    var item = GetFromPool();
                    SetItemIndex(item, i);
                    PositionItem(item, i);
                    RenderItem(item, _data[i]);
                    _activeItems.Add(item);
                }
            }
        }

        /// <summary>
        /// Renderiza un item usando el callback.
        /// </summary>
        private void RenderItem(GameObject itemGO, T data)
        {
            if (_renderCallback != null)
            {
                try
                {
                    _renderCallback(data, itemGO);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"❌ VirtualList: Error renderizando item: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Posiciona un item en el índice dado.
        /// </summary>
        private void PositionItem(GameObject itemGO, int index)
        {
            var rect = itemGO.GetComponent<RectTransform>();
            float yPos = -(index * (itemHeight + spacing));

            rect.anchoredPosition = new Vector2(0, yPos);
            rect.sizeDelta = new Vector2(0, itemHeight);
        }

        /// <summary>
        /// Obtiene un item del pool (o crea uno nuevo).
        /// </summary>
        private GameObject GetFromPool()
        {
            GameObject item;

            if (_pooledItems.Count > 0)
            {
                item = _pooledItems.Pop();
            }
            else
            {
                item = Instantiate(_itemPrefab, _contentRect);

                var rect = item.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0, 1);
                rect.anchorMax = new Vector2(1, 1);
                rect.pivot = new Vector2(0.5f, 1);
            }

            item.SetActive(true);
            return item;
        }

        /// <summary>
        /// Retorna un item al pool.
        /// </summary>
        private void ReturnToPool(GameObject item)
        {
            item.SetActive(false);
            _pooledItems.Push(item);
        }

        /// <summary>
        /// Limpia todos los items activos.
        /// </summary>
        private void ClearAllItems()
        {
            foreach (var item in _activeItems)
            {
                ReturnToPool(item);
            }

            _activeItems.Clear();
            _firstVisibleIndex = -1;
            _lastVisibleIndex = -1;
        }

        /// <summary>
        /// Verifica si un item en el índice dado está activo.
        /// </summary>
        private bool IsItemActive(int index)
        {
            foreach (var item in _activeItems)
            {
                if (GetItemIndex(item) == index)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Obtiene el índice de un item.
        /// </summary>
        private int GetItemIndex(GameObject item)
        {
            var indexComponent = item.GetComponent<VirtualListItemIndex>();
            return indexComponent != null ? indexComponent.Index : -1;
        }

        /// <summary>
        /// Establece el índice de un item.
        /// </summary>
        private void SetItemIndex(GameObject item, int index)
        {
            var indexComponent = item.GetComponent<VirtualListItemIndex>();

            if (indexComponent == null)
            {
                indexComponent = item.AddComponent<VirtualListItemIndex>();
            }

            indexComponent.Index = index;
        }

        /// <summary>
        /// Refresca un item específico (útil para updates).
        /// </summary>
        public void RefreshItem(int index)
        {
            if (index < 0 || index >= _data.Count) return;

            foreach (var item in _activeItems)
            {
                if (GetItemIndex(item) == index)
                {
                    RenderItem(item, _data[index]);
                    break;
                }
            }
        }

        /// <summary>
        /// Hace scroll a un índice específico.
        /// </summary>
        public void ScrollToIndex(int index)
        {
            if (index < 0 || index >= _data.Count) return;

            float targetY = index * (itemHeight + spacing);
            _contentRect.anchoredPosition = new Vector2(_contentRect.anchoredPosition.x, targetY);

            UpdateVisibleItems(true);
        }

        private void OnDestroy()
        {
            // Limpiar pool
            while (_pooledItems.Count > 0)
            {
                var item = _pooledItems.Pop();
                if (item != null) Destroy(item);
            }

            foreach (var item in _activeItems)
            {
                if (item != null) Destroy(item);
            }
        }

        // Propiedades públicas
        public int DataCount => _data?.Count ?? 0;
        public int ActiveItemsCount => _activeItems.Count;
        public int PoolSize => _pooledItems.Count;
        public (int first, int last) VisibleRange => (_firstVisibleIndex, _lastVisibleIndex);
    }

    /// <summary>
    /// Componente helper para almacenar el índice del item.
    /// </summary>
    internal class VirtualListItemIndex : MonoBehaviour
    {
        public int Index { get; set; } = -1;
    }
}
