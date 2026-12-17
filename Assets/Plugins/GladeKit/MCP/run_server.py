"""GladeKit MCP Server runner — loads local gladekit_mcp package from this directory.

Usage:
    uv run --with gladekit-mcp python Assets/Plugins/GladeKit/MCP/run_server.py
"""

import os
import sys

# Ensure our local copy takes precedence over any installed gladekit-mcp
_local_dir = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, _local_dir)

from gladekit_mcp import main

if __name__ == "__main__":
    main()
